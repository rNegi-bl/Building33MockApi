using Building33MockApi.Model;
using System.Text.Json;

namespace Building33MockApi.Services;

public class MessageService
{
    private readonly ICacheHandler _cacheHandler;
    private readonly BuildingOptions _building;
    private readonly ILogger<MessageService> _logger;

    public MessageService(ICacheHandler cacheHandler, BuildingOptions building, ILogger<MessageService> logger)
    {
        _cacheHandler = cacheHandler;
        _building = building;
        _logger = logger;
    }
    public async Task<bool> CreateStorageItemRequest(RsiPostMessage request)
    {
        try
        {
            var dataString = JsonSerializer.Serialize(request);
            var key = _building.KeyPrefix + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss.FFFFFFF");
            await _cacheHandler.StringSetAsync(key, dataString);
        }
        catch(Exception ex)
        {
            _logger.LogError(ex, "Error storing message");
            return false;
        }
        return true;
    }
}
