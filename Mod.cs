using System.Reflection;
using SPTarkov.Server.Core.Services;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;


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

                grid.Properties.Filters = [
                    new(){
                        ExcludedFilter=[],
                        Filter=[BaseClasses.ITEM]
                    }
                ];
            }
        }

        return Task.CompletedTask;
    }
}
