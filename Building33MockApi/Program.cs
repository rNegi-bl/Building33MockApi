using Building33MockApi.Services;
using Elastic.CommonSchema.Serilog;
using Elastic.Ingest.Elasticsearch;
using Elastic.Serilog.Sinks;
using Serilog;
using StackExchange.Redis;

namespace Building33MockApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddHttpContextAccessor();

            //builder.Host.UseSerilog((context, configuration) =>
            //{
            //    var httpAccessor = context.Configuration.Get<HttpContextAccessor>();
            //    configuration.ReadFrom.Configuration(context.Configuration)
            //                 .Enrich.WithEcsHttpContext(httpAccessor)
            //                 .Enrich.WithEnvironmentName()
            //                 .WriteTo.ElasticCloud(context.Configuration["ElasticCloud:CloudId"], context.Configuration["ElasticCloud:CloudUser"], context.Configuration["ElasticCloud:CloudPass"], opts =>
            //                 {
            //                     opts.DataStream = new Elastic.Ingest.Elasticsearch.DataStreams.DataStreamName("gateway-building33mockapi-new-logs");
            //                     opts.BootstrapMethod = BootstrapMethod.Failure;
            //                 });
            //});

            builder.Host.UseSerilog((context, configuration) =>
            {
                configuration.ReadFrom.Configuration(context.Configuration);
            });

            var connectionString = Environment.GetEnvironmentVariable("REDIS_HOST");
            if(String.IsNullOrEmpty(connectionString))
            {
                connectionString = builder.Configuration.GetConnectionString("RedisConnection");
            }

            if (String.IsNullOrEmpty(connectionString))
            {
                throw new Exception("The connection string for Redis is empty!!!");
            }

            builder.Services.AddSingleton<IRedisDbProvider>(provider =>
            {
                return new RedisDbProvider(connectionString);
            });
            builder.Services.AddSingleton<ICacheHandler, RedisCacheHandler>();

            var buildingNumber = builder.Configuration["Building:Number"];
            if (buildingNumber is not ("31" or "32" or "33"))
            {
                throw new Exception("Building:Number must be 31, 32, or 33.");
            }

            var building = new BuildingOptions(buildingNumber);
            if (string.Equals(Environment.GetEnvironmentVariable("BUILDING_USE_LOCAL_URLS"), "true", StringComparison.OrdinalIgnoreCase))
            {
                builder.WebHost.UseUrls(building.Urls);
            }
            builder.Services.AddSingleton(building);
            builder.Services.AddScoped<MessageService>();
            builder.Services.AddHostedService<BuildingSubscriptionWorker>();

            builder.Services.AddControllers();
            builder.Services.AddRazorPages();

            builder.Services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = $"Building {building.Number} API", Version = "v1" });
            });

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowAll", builder => builder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
            });

            var app = builder.Build();

            app.UseSerilogRequestLogging();

            // Configure the HTTP request pipeline.
            //if (app.Environment.IsDevelopment())
            //{
            app.UseSwagger();
            app.UseSwaggerUI();
            //}
            app.UseCors("AllowAll");
            app.MapSwagger();
            app.MapRazorPages();
            app.MapControllers();

            app.Run();
        }
    }
}
