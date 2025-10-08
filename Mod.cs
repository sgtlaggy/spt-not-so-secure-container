using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Server.Core.Helpers;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Utils;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;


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

[Injectable(TypePriority = OnLoadOrder.PostDBModLoader + 1)]
public class Mod : IOnLoad
{
    protected ISptLogger<Mod> _logger;
    protected DatabaseService _db;
    protected JsonUtil _json;

    protected Config? _config;
    protected string _modDir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;

    public Mod(
        ISptLogger<Mod> logger,
        DatabaseService db,
        JsonUtil json,
        ISptLogger<Patch> patchLogger,
        InventoryHelper inventoryHelper,
        ItemHelper itemHelper,
        RandomUtil random
    )
    {
        _logger = logger;
        _db = db;
        _json = json;

        try
        {
            _config = json.DeserializeFromFile<Config>(Path.Join(_modDir, "config.json"));
        }
        catch (JsonException)
        {
            _logger.Error("Invalid config.");
            return;
        }

        if (_config is null)
        {
            _logger.Error("Invalid config.");
            return;
        }

        List<string> deleteFrom = [];
        if (_config!.DeleteSecureContainerContents)
        {
            deleteFrom.Add("secure container");
        }
        if (_config.DeleteSpecialSlotContents)
        {
            deleteFrom.Add("special slots");
        }

        if (deleteFrom.Count > 0 && ((_config.DeletionChanceAll > 0)
                                     || (_config.DeletionChanceIndividual > 0)))
        {
            var deleteFromString = String.Join(" and ", deleteFrom);
            // _logger.Info($"Patching to delete items from {deleteFromString} on death.");
        }

        Patch.Inject(_config, patchLogger, db, inventoryHelper, itemHelper, random);
        new Patch().Enable();
    }

    public Task OnLoad()
    {
        if (_config is null || !_config.RemoveSecureContainerFilter)
        {
            return Task.CompletedTask;
        }

        // _logger.Info("Allowing all items in secure containers.");

        var secureContainers = _db.GetItems().Values.Where(item => item.Parent == BaseClasses.MOB_CONTAINER);
        foreach (var container in secureContainers)
        {
            if (container.Properties is null || container.Properties.Grids is null)
            {
                continue;
            }

            foreach (var grid in container.Properties.Grids)
            {
                if (grid.Properties is null)
                {
                    continue;
                }

                grid.Properties.Filters = default;
            }
        }

        return Task.CompletedTask;
    }
}

public record ModMetadata : AbstractModMetadata
{
    public override string ModGuid { get; init; } = "com.sgtlaggy.notsossecurecontainer";
    public override string Name { get; init; } = "Not So Secure Container";
    public override string Author { get; init; } = "sgtlaggy";
    public override SemanticVersioning.Version Version { get; init; } = new(Assembly.GetExecutingAssembly().GetName().Version!.ToString(3));
    public override string? Url { get; init; } = "https://github.com/sgtlaggy/spt-not-so-secure-container";
    public override string License { get; init; } = "MIT";
    public override SemanticVersioning.Range SptVersion { get; init; } = new("~4.0.0");
    public override List<string>? Contributors { get; init; }
    public override List<string>? Incompatibilities { get; init; }
    public override Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public override bool? IsBundleMod { get; init; }
}
