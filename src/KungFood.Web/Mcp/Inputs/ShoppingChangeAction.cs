using System.Text.Json.Serialization;

namespace KungFood.Web.Mcp.Inputs;

[JsonConverter(typeof(JsonStringEnumConverter<ShoppingChangeAction>))]
internal enum ShoppingChangeAction
{
    [JsonStringEnumMemberName("add")]
    Add,

    [JsonStringEnumMemberName("check")]
    Check,

    [JsonStringEnumMemberName("uncheck")]
    Uncheck,

    [JsonStringEnumMemberName("remove")]
    Remove,
}
