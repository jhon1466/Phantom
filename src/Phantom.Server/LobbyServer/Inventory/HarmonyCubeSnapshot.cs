using Phantom.Server.Data;

namespace Phantom.Server.LobbyServer.Inventory;

internal static class HarmonyCubeSnapshot
{
    internal static void AddTo(User user, ICollection<NetUserHarmonyCubeData> battleCubes,
        ICollection<NetUserHarmonyCubeData> arenaCubes)
    {
        lock (user)
        {
            var knownCubes = GameData.Instance.ItemHarmonyCubeTable;
            foreach (var item in user.Items)
            {
                if (item.Count <= 0 || !knownCubes.ContainsKey(item.ItemType))
                    continue;

                var battleCube = new NetUserHarmonyCubeData
                {
                    Isn = item.Isn,
                    Tid = item.ItemType,
                    Lv = item.Level
                };

                // Both modes use the same owned cube. The saved character slots belong to Battle.
                arenaCubes.Add(battleCube.Clone());
                battleCube.CsnList.AddRange(item.CsnList.Append(item.Csn).Where(csn => csn > 0).Distinct());
                battleCubes.Add(battleCube);
            }
        }
    }
}
