using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Helpers.InRaid;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Items;
using SPTarkov.Server.Core.Utils;


namespace NotSoSecureContainer;

[Injectable]
public class Patch : AbstractPatch
{
    protected static Config _config = default!;
    protected static TemplateTable _templates = default!;
    protected static InventoryHelper _inventoryHelper = default!;
    protected static ItemBaseClassService _baseClassService = default!;
    protected static RandomUtil _random = default!;

    public Patch(
        Config config,
        TemplateTable templates,
        InventoryHelper inventoryHelper,
        ItemBaseClassService baseClassService,
        RandomUtil random
    )
    {
        _config = config;
        _templates = templates;
        _inventoryHelper = inventoryHelper;
        _baseClassService = baseClassService;
        _random = random;
    }

    protected override MethodBase GetTargetMethod()
    {
        return typeof(InRaidHelper).GetMethod(nameof(InRaidHelper.DeleteInventory))!;
    }

    [PatchPostfix]
    public static void DeleteInventoryPatch(
        bool __runOriginal,
        InRaidHelper __instance,
        PmcData pmcData,
        MongoId sessionId)
    {
        if (!__runOriginal)
        {
            return;
        }

        var dbItems = _templates.Items;
        var pmcItems = pmcData.Inventory!.Items!;
        var pmcItemsMap = GenerateItemsMap(pmcItems);

        HashSet<MongoId> parentItemContainers = [];
        HashSet<MongoId> itemsAtRisk = [];
        if (_config.DeleteSecureContainerContents)
        {
            var secureContainer = pmcItems.Find((i) => (
                String.Equals(i.SlotId, EquipmentSlots.SecuredContainer.ToString())
                && String.Equals(i.ParentId, pmcData.Inventory.Equipment))
            );
            if (secureContainer is not null)
            {
                parentItemContainers.Add(secureContainer.Id);
                itemsAtRisk.UnionWith(FindAndReturnChildrenByItems(pmcItems, secureContainer.Id));
            }
        }
        if (_config.DeleteSpecialSlotContents)
        {
            var pocketsId = pmcItems.Find(i => (
                String.Equals(i.SlotId, EquipmentSlots.Pockets.ToString())
                && String.Equals(i.ParentId, pmcData.Inventory.Equipment) // filter out mannequins
            ))!.Id;
            parentItemContainers.Add(pocketsId);

            var specialSlotItems = pmcItems.FindAll(i => (
                (i.SlotId?.StartsWith("SpecialSlot") ?? false)
                && String.Equals(i.ParentId, pocketsId) // filter out mannequins
            ));

            foreach (var item in specialSlotItems)
            {
                itemsAtRisk.UnionWith(pmcItems.GetItemWithChildrenTpls(item.Id));
            }
        }

        HashSet<string> exempt = [];
        HashSet<string> toDelete = [];

        foreach (var itemId in itemsAtRisk)
        {
            var item = pmcItemsMap[itemId];
            if (IncludesItemOrParents(_config.ExemptItems, item.Template))
            {
                do
                {
                    exempt.Add(item.Id);
                    pmcItemsMap.TryGetValue(item.ParentId!, out item);
                } while (!parentItemContainers.Contains(item!.Id));
            }
            // also exempt ammo in ammo boxes or mags and soft armor inserts
            else if ((item.SlotId != "cartridges")
                     && (dbItems[item.Template].Parent != BaseClasses.BUILT_IN_INSERTS))
            {
                toDelete.Add(item.Id);
            }
        }

        var shouldDeleteAll = _random.GetChance100(_config.DeletionChanceAll);

        toDelete.ExceptWith(exempt);
        foreach (var itemId in toDelete)
        {
            var shouldDelete = _random.GetChance100(_config.DeletionChanceIndividual);

            if (!(shouldDeleteAll || shouldDelete))
            {
                continue;
            }

            _inventoryHelper.RemoveItem(pmcData, itemId, sessionId);
        }
    }

    public static bool IncludesItemOrParents(HashSet<MongoId> ids, MongoId tpl)
    {
        var items = _templates.Items;
        var item = items[tpl];

        if (ids.Contains(tpl))
        {
            return true;
        }

        return _baseClassService.ItemHasBaseClass(tpl, ids);
    }

    public static Dictionary<MongoId, Item> GenerateItemsMap(IEnumerable<Item> inventory)
    {
        var map = new Dictionary<MongoId, Item>();
        foreach (var item in inventory)
        {
            map.Add(item.Id, item);
        }
        return map;
    }

    public static HashSet<MongoId> FindAndReturnChildrenByItems(IEnumerable<Item> inventory, MongoId itemId)
    {
        HashSet<MongoId> items = inventory.GetItemWithChildrenTpls(itemId).ToHashSet();
        items.Remove(itemId);
        return items;
    }
}

[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class PatchLoader(IEnumerable<IRuntimePatch> patches) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return Task.CompletedTask;
    }
}
