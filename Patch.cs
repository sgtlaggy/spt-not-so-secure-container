using System.Reflection;
using SPTarkov.Server.Core.Helpers;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Services;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Reflection.Patching;


namespace NotSoSecureContainer;

public class DeleteSecurePatch : AbstractPatch
{
    protected static Config _config;
    protected static ISptLogger<DeleteSecurePatch> _logger;
    protected static DatabaseService _db;
    protected static InventoryHelper _inventoryHelper;
    protected static SecureContainerHelper _secureContainerHelper;
    protected static ItemHelper _itemHelper;
    protected static RandomUtil _random;

    protected override MethodBase GetTargetMethod()
    {
        return typeof(InRaidHelper).GetMethod(nameof(InRaidHelper.DeleteInventory));
    }

    [PatchPostfix]
    public static void DeleteInventoryPatch(
        bool __runOriginal,
        InRaidHelper __instance,
        PmcData pmcData,
        string sessionId)
    {
        if (!__runOriginal)
        {
            return;
        }

        var dbItems = _db.GetItems();
        var pmcItems = pmcData.Inventory.Items;
        var pmcItemsMap = _itemHelper.GenerateItemsMap(pmcItems);

        List<string> itemsAtRisk = [];
        if (_config.DeleteSecureContainerContents)
        {
            itemsAtRisk.AddRange(_secureContainerHelper.GetSecureContainerItems(pmcItems));
        }
        if (_config.DeleteSpecialSlotContents)
        {
            var pocketsId = pmcItems.Find(i => (
                (i.SlotId == "Pockets")
                && (i.ParentId == pmcData.Inventory.Equipment) // filter out mannequins
            )).Id;
            var specialSlotItems = pmcItems.FindAll(i => (
                (i.SlotId.StartsWith("SpecialSlot"))
                && (i.ParentId == pocketsId) // again, filter out mannequins
            ));

            foreach (var item in specialSlotItems)
            {
                itemsAtRisk.AddRange(_itemHelper.FindAndReturnChildrenByItems(pmcItems, item.Id));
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
                    parent = itemsAtRisk.Find(i => i == pmcItemsMap[parent].ParentId);
                } while (parent is not null);
            }
            // also exempt ammo in ammo boxes or mags and soft armor inserts
            else if (!((item.SlotId == "cartridges")
                         || (dbItems[item.Template].Parent == BaseClasses.BUILT_IN_INSERTS)))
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

    private static bool IncludesItemOrParents(List<string> ids, string tpl)
    {
        var items = _db.GetItems();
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

    public static void Inject(
        Config config,
        ISptLogger<DeleteSecurePatch> logger,
        DatabaseService db,
        InventoryHelper inventoryHelper,
        SecureContainerHelper secureContainerHelper,
        ItemHelper itemHelper,
        RandomUtil random
    )
    {
        _config = config;
        _logger = logger;
        _db = db;
        _inventoryHelper = inventoryHelper;
        _secureContainerHelper = secureContainerHelper;
        _itemHelper = itemHelper;
        _random = random;
    }
}
