using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Building33MockApi.Pages
{
    public class MessagesModel : PageModel
    {
        private readonly ICacheHandler _cacheHandler;
        private readonly BuildingOptions _building;
        public readonly ILogger<MessagesModel> _logger;

        public List<KeyValuePair<string, string>> Messages { get; set; } = new();

        public string BuildingNumber => _building.Number;

        public MessagesModel(ICacheHandler cacheHandler, BuildingOptions building, ILogger<MessagesModel> logger)
        {
            _cacheHandler = cacheHandler;
            _building = building;
            _logger = logger;
        }

        public void OnGet()
        {
            Messages = LoadMessages();
        }

        public IActionResult OnGetList()
        {
            var messages = LoadMessages()
                .OrderByDescending(message => message.Key)
                .Select(message => new { time = message.Key, message = message.Value });
            return new JsonResult(messages);
        }

        private List<KeyValuePair<string, string>> LoadMessages()
        {
            var messages = new List<KeyValuePair<string, string>>();
            var keys = _cacheHandler.StringGetAll(_building.KeyPrefix + "*");

            foreach (var key in keys)
            {
                var value = _cacheHandler.StringGetAsync(key).Result;
                var time = key.ToString().Substring(_building.KeyPrefix.Length);
                messages.Add(new KeyValuePair<string, string>(time, value ?? string.Empty));
            }

            return messages;
        }
    }
}
