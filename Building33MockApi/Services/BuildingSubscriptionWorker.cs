using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Building33MockApi.Model;

namespace Building33MockApi.Services;

public sealed class BuildingSubscriptionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _configuration;
    private readonly BuildingOptions _building;
    private readonly ILogger<BuildingSubscriptionWorker> _logger;
    private ServiceBusClient? _client;
    private ServiceBusProcessor? _processor;

    public BuildingSubscriptionWorker(IServiceScopeFactory scopes, IConfiguration configuration, BuildingOptions building, ILogger<BuildingSubscriptionWorker> logger)
    {
        _scopes = scopes;
        _configuration = configuration;
        _building = building;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_SERVICE_BUS_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString) || !connectionString.Contains("Endpoint=", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Building {BuildingNumber} has no Service Bus connection and will not listen for messages.", _building.Number);
            return;
        }

        var topic = _configuration["ServiceBus:Topic"] ?? "newrsimessagesubmitted.integrationevent";
        var subscription = _configuration["ServiceBus:Subscription"] ?? $"building_{_building.Number}";

        _client = new ServiceBusClient(connectionString);
        _processor = _client.CreateProcessor(topic, subscription, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 1
        });
        _processor.ProcessMessageAsync += HandleMessage;
        _processor.ProcessErrorAsync += HandleError;

        _logger.LogInformation("Building {BuildingNumber} is listening on {Topic}/{Subscription}.", _building.Number, topic, subscription);
        await _processor.StartProcessingAsync(stoppingToken);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_processor is not null)
        {
            await _processor.StopProcessingAsync(cancellationToken);
            await _processor.DisposeAsync();
        }

        if (_client is not null)
        {
            await _client.DisposeAsync();
        }

        await base.StopAsync(cancellationToken);
    }

    private async Task HandleMessage(ProcessMessageEventArgs args)
    {
        RsiPostMessage? message;
        try
        {
            message = ReadRsi(args.Message.Body.ToString());
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Building {BuildingNumber} could not read a Service Bus message.", _building.Number);
            await args.DeadLetterMessageAsync(args.Message, "InvalidMessage", ex.Message);
            return;
        }

        if (message is null || !string.Equals(message.StorageLocationCode, _building.Number, StringComparison.Ordinal))
        {
            _logger.LogWarning("Building {BuildingNumber} left a message for storage location {StorageLocationCode} unstored.", _building.Number, message?.StorageLocationCode);
            await args.CompleteMessageAsync(args.Message);
            return;
        }

        using var scope = _scopes.CreateScope();
        var messages = scope.ServiceProvider.GetRequiredService<MessageService>();
        var stored = await messages.CreateStorageItemRequest(message);
        if (!stored)
        {
            await args.AbandonMessageAsync(args.Message);
            return;
        }

        _logger.LogInformation("Building {BuildingNumber} stored RSI {Identifier} from its subscription.", _building.Number, message.Identifier);
        await args.CompleteMessageAsync(args.Message);
    }

    private Task HandleError(ProcessErrorEventArgs args)
    {
        _logger.LogError(args.Exception, "Building {BuildingNumber} Service Bus listener failed.", _building.Number);
        return Task.CompletedTask;
    }

    private static RsiPostMessage? ReadRsi(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("RsiMessage", out var rsiMessage)
            && !document.RootElement.TryGetProperty("rsiMessage", out rsiMessage))
        {
            return null;
        }

        return rsiMessage.Deserialize<RsiPostMessage>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }
}
