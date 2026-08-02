using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Utils.Json.Converters;
using SPTarkov.Server.Web.Models.Configs;
using SPTarkov.Server.Web.Services;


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
    public HashSet<MongoId> ExemptItems { get; set; } = [];
}



public class ConfigRegistration : IOnDIConstruct
{
    public static async Task OnDIConstructAsync(
        IServiceCollection serviceCollection,
        CancellationToken cancellationToken
    )
    {
        var modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        var jsonSerializerOptions = new JsonSerializerOptions()
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new StringToMongoIdConverter() }
        };

        var configJson = await File.ReadAllTextAsync(Path.Join(modDir, "config.json"), cancellationToken);
        var config = JsonSerializer.Deserialize<Config>(configJson, jsonSerializerOptions)!;

        serviceCollection.AddSingleton(config);
    }
}

[Injectable(InjectionType = InjectionType.Singleton)]
public class ConfigEditorProvider(Config config, ModHelper modHelper) : IConfigEditorConfigProvider
{
    public IEnumerable<ConfigEditorConfigRegistration> GetConfigs()
    {
        var metadata = new ModMetadata();
        var modDir = modHelper.GetAbsolutePathToModFolder();
        yield return ConfigEditorConfigRegistration.Create(
            metadata.ModGuid,
            metadata.Name,
            config,
            Path.Combine(modDir, "config.json")
        );
    }
}
