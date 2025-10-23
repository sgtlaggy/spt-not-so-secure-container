using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Utils;
using SPTarkov.DI.Annotations;


namespace NotSoSecureContainer;

public class Config
{
    [JsonPropertyName("deleteSpecialSlotContents")]
    public bool DeleteSpecialSlotContents { get; set; }

    [JsonPropertyName("deleteSecureContainerContents")]
    public bool DeleteSecureContainerContents { get; set; }

    [JsonPropertyName("removeSecureContainerFilter")]
    public bool RemoveSecureContainerFilter { get; set; }

    [JsonPropertyName("deletionChanceAll")]
    public int DeletionChanceAll { get; set; }

    [JsonPropertyName("deletionChanceIndividual")]
    public int DeletionChanceIndividual { get; set; }

    [JsonPropertyName("exemptItems")]
    public List<string> ExemptItems { get; set; } = [];
}

[Injectable(InjectionType.Singleton)]
public class ConfigService
{
    private Config? _config { get; set; }
    protected string _modDir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;

    public ConfigService(ISptLogger<ConfigService> logger, JsonUtil jsonUtil)
    {
        try
        {
            _config = jsonUtil.DeserializeFromFile<Config>(Path.Join(_modDir, "config.json"));
        }
        catch (JsonException e)
        {
            logger.Error(e.ToString());
        }
    }

    public Config GetConfig()
    {
        if (_config is null)
        {
            throw new Exception();
        }

        return _config;
    }
}
