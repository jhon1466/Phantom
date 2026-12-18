using Phantom.Server.Data;
using Phantom.Server.Database;
using Phantom.Server.Utils;

namespace Phantom.Server.LobbyServer.Inventory;

internal static class EquipmentTransfer
{
    internal static void Equip(User user, long isn, long destination, Dictionary<long, DbItemData> changed)
    {
        var incoming = user.Items.FirstOrDefault(item => item.Isn == isn);
        if (incoming is null)
            return;

        changed[isn] = incoming;
        var data = GameData.Instance;
        if (incoming.Csn == destination || incoming.Count <= 0 ||
            !data.ItemEquipTable.TryGetValue(incoming.ItemType, out var equipment) ||
            !CanWear(user, destination, equipment))
            return;

        var source = incoming.Csn;
        var position = NetUtils.GetItemPos(user, isn);
        var displaced = user.Items.Where(item => item.Csn == destination && item.Isn != isn &&
            data.ItemEquipTable.TryGetValue(item.ItemType, out var worn) &&
            worn.ItemSubType == equipment.ItemSubType).ToArray();

        if ((source != 0 && equipment.ItemRare == EquipmentRarityType.T10) ||
            displaced.Any(item => data.ItemEquipTable[item.ItemType].ItemRare == EquipmentRarityType.T10))
            return;

        var canSwap = source != 0 && displaced.Length == 1 &&
            CanWear(user, source, data.ItemEquipTable[displaced[0].ItemType]) &&
            !user.Items.Any(item => item.Csn == source && item.Isn != isn &&
                data.ItemEquipTable.TryGetValue(item.ItemType, out var worn) &&
                worn.ItemSubType == equipment.ItemSubType);

        if (source == 0 && incoming.Count > 1)
        {
            var equipped = incoming.CopyForInventoryReward();
            equipped.Isn = user.GenerateUniqueItemId();
            equipped.Count = 1;
            user.Items.Add(equipped);
            incoming.Count--;
            incoming = equipped;
        }

        foreach (var item in displaced)
        {
            item.Csn = canSwap ? source : 0;
            item.Position = canSwap ? position : 0;
            changed[item.Isn] = item;
        }

        incoming.Csn = destination;
        incoming.Position = position;
        changed[incoming.Isn] = incoming;
    }

    private static bool CanWear(User user, long csn, ItemEquipRecord equipment)
    {
        var character = user.Characters.FirstOrDefault(character => character.Csn == csn);
        return character != null &&
            GameData.Instance.CharacterTable.TryGetValue(character.Tid, out var record) &&
            (equipment.Class == CharacterClassType.All || equipment.Class == record.Class);
    }
}
