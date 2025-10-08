using System.Reflection;
using SPTarkov.Server.Core.Helpers;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Reflection.Patching;


namespace NotSoSecureContainer;

public class Patch : AbstractPatch
{
    protected static Config? _config;
    protected static ISptLogger<Patch>? _logger;
    protected static DatabaseService? _db;
    protected static InventoryHelper? _inventoryHelper;
    protected static ItemHelper? _itemHelper;
    protected static RandomUtil? _random;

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

        var dbItems = _db!.GetItems();
        var pmcItems = pmcData.Inventory!.Items!;
        var pmcItemsMap = GenerateItemsMap(pmcItems);

        List<MongoId> itemsAtRisk = [];
        if (_config!.DeleteSecureContainerContents)
        {
            var secureContainer = pmcItems.Find((i) => (
                String.Equals(i.ParentId, pmcData.Inventory.Equipment)
                && (i.SlotId == EquipmentSlots.SecuredContainer.ToString())));
            if (secureContainer is not null)
            {
                itemsAtRisk.AddRange(FindAndReturnChildrenByItems(pmcItems, secureContainer.Id));
            }
        }
        if (_config.DeleteSpecialSlotContents)
        {
            var pocketsId = pmcItems.Find(i => (
                (i.SlotId == EquipmentSlots.Pockets.ToString())
                && String.Equals(i.ParentId, pmcData.Inventory.Equipment) // filter out mannequins
            ))!.Id;
            var specialSlotItems = pmcItems.FindAll(i => (
                (i.SlotId?.StartsWith("SpecialSlot") ?? false)
                && String.Equals(i.ParentId, pocketsId) // filter out mannequins
            ));

            foreach (var item in specialSlotItems)
            {
                itemsAtRisk.Add(item.Id);
                itemsAtRisk.AddRange(FindAndReturnChildrenByItems(pmcItems, item.Id));
            }
        }

        HashSet<string> exempt = [];
        HashSet<string> toDelete = [];

        foreach (var itemId in itemsAtRisk)
        {
            var item = pmcItemsMap[itemId];
            if (IncludesItemOrParents(_config.ExemptItems, item.Template))
            {
                var parent = item.Id;
                do
                {
                    exempt.Add(parent);
                    parent = itemsAtRisk.Find(i => i == pmcItemsMap[parent].ParentId!);
                } while (!parent.IsEmpty);
            }
            // also exempt ammo in ammo boxes or mags and soft armor inserts
            else if (!((item.SlotId == "cartridges")
                       || (dbItems[item.Template].Parent == BaseClasses.BUILT_IN_INSERTS)))
            {
                toDelete.Add(item.Id);
            }
        }

        var shouldDeleteAll = _random!.GetChance100(_config.DeletionChanceAll);

        toDelete.ExceptWith(exempt);
        foreach (var itemId in toDelete)
        {
            var shouldDelete = _random.GetChance100(_config.DeletionChanceIndividual);

            if (!(shouldDeleteAll || shouldDelete))
            {
                continue;
            }

            _inventoryHelper!.RemoveItem(pmcData, itemId, sessionId);
        }
    }

    public static bool IncludesItemOrParents(List<string> ids, string tpl)
    {
        var items = _db!.GetItems();
        var item = items[tpl];

        if (ids.Contains(tpl))
        {
            return true;
        }

        while (!String.IsNullOrEmpty(item.Parent))
        {
            item = items[item.Parent];
            if (ids.Contains(item.Id))
            {
                return true;
            }
        }

        return false;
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

    public static IEnumerable<MongoId> FindAndReturnChildrenByItems(IEnumerable<Item> inventory, MongoId itemId)
    {
        HashSet<MongoId> items = [];

        bool updated;
        do
        {
            updated = false;
            foreach (var item in inventory)
            {
                if (((item.ParentId is not null)
                     && (item.ParentId.Equals(itemId) || items.Contains(item.ParentId)))
                    && !(items.Contains(item.Id)))
                {
                    items.Add(item.Id);
                    updated = true;
                }
            }
        } while (updated);

        return items;
    }

    public static void Inject(
        Config config,
        ISptLogger<Patch> logger,
        DatabaseService db,
        InventoryHelper inventoryHelper,
        ItemHelper itemHelper,
        RandomUtil random
    )
    {
        _config = config;
        _logger = logger;
        _db = db;
        _inventoryHelper = inventoryHelper;
        _itemHelper = itemHelper;
        _random = random;
    }
}
