using System.Reflection;
using SPTarkov.Server.Core.Services;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;


namespace NotSoSecureContainer;

[Injectable(TypePriority = OnLoadOrder.PostDBModLoader + 1)]
public class Mod(
    DatabaseService _db,
    ConfigService _config
) : IOnLoad
{
    protected string _modDir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;

    public Task OnLoad()
    {
        var config = _config.GetConfig();

        new Patch().Enable();

        if (!config.RemoveSecureContainerFilter)
        {
            return Task.CompletedTask;
        }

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

                grid.Properties.Filters = [];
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
