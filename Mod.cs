using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;


namespace NotSoSecureContainer;

[Injectable(TypePriority = OnLoadOrder.PostLoad + 1)]
public class Mod(
    TemplateTable _templates,
    Config _config
) : IOnLoad
{
    protected string _modDir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (!_config.RemoveSecureContainerFilter)
        {
            return Task.CompletedTask;
        }

        var secureContainers = _templates.Items.Values.Where(item => item.Parent == BaseClasses.MOB_CONTAINER);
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
