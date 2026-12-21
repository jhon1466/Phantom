using Phantom.Server.Data;
using Phantom.Server.Utils;

namespace Phantom.Server.LobbyServer.Outpost.Recycle;

internal static class ResearchProgression
{
    private const int LastVerifiedGeneralResearchLevel = 280;

    internal static bool CanUnlock(User user, RecycleResearchStatRecord research)
    {
        if (research.UnlockConditionId > 0 &&
            (!user.ResearchProgress.TryGetValue(research.UnlockConditionId, out var prerequisite) ||
             prerequisite.Level < research.UnlockLevel))
            return false;

        return research.UnlockCurrencyValue == 0 ||
            (research.UnlockCurrencyValue > 0 &&
             user.SubtractCurrency(research.UnlockCurrencyId, research.UnlockCurrencyValue));
    }

    internal static DbItemData? TryLevelUp(User user, RecycleResearchStatRecord research,
        RecycleRoomResearchProgress progress, DbItemData? requiredStack = null)
    {
        int targetLevel = progress.Level + 1;
        var cost = GameData.Instance.RecycleResearchLevels.Values.FirstOrDefault(row =>
            row.RecycleType == research.RecycleType && row.RecycleSubType == research.RecycleSubType &&
            row.RecycleLevel == progress.Level);
        if (cost == null || cost.ItemValue <= 0)
        {
            Logging.WriteLine($"[recycling-room] Research {research.Id} level {targetLevel}: no valid upgrade cost.", LogType.Info);
            return null;
        }

        int requiredSynchroLevel = GetRequiredSynchroLevel(research.RecycleType, targetLevel, cost.LimitSynchroLevel);
        int synchroLevel = user.GetSynchroLevel();
        if (synchroLevel < requiredSynchroLevel)
        {
            Logging.WriteLine($"[recycling-room] Research {research.Id} level {targetLevel}: Synchro {synchroLevel}, requires {requiredSynchroLevel}.", LogType.Info);
            return null;
        }

        if (requiredStack != null && requiredStack.ItemType != cost.ItemId)
            return null;

        var stacks = user.Items.Where(entry => entry.ItemType == cost.ItemId && entry.Csn == 0).ToList();
        long available = stacks.Sum(entry => (long)entry.Count);
        long remaining = available - cost.ItemValue;
        if (stacks.Count == 0 || remaining < 0 || remaining > int.MaxValue)
        {
            Logging.WriteLine($"[recycling-room] Research {research.Id} level {targetLevel}: item {cost.ItemId}, available {available}, cost {cost.ItemValue}.", LogType.Info);
            return null;
        }

        // The General Research response carries one item update. Keep the first inventory ISN
        // and report the remaining quantity across all stacks of this material.
        var item = stacks[0];
        item.Count = (int)remaining;
        foreach (var extra in stacks.Skip(1))
            user.Items.Remove(extra);

        progress.Level = targetLevel;
        UpdateStats(research, progress);
        return item;
    }

    private static int GetRequiredSynchroLevel(RecycleType researchType, int targetLevel, int configuredLevel)
    {
        if (researchType != RecycleType.Personal || targetLevel > LastVerifiedGeneralResearchLevel)
            return configuredLevel;

        // General Research 11 requires Synchro 80, then each block of 10 requires 20 more.
        return targetLevel <= 10 ? 1 : 80 + (targetLevel - 11) / 10 * 20;
    }

    internal static void UpdateStats(RecycleResearchStatRecord research, RecycleRoomResearchProgress progress)
    {
        progress.Attack = research.Attack * progress.Level;
        progress.Defense = research.Defence * progress.Level;
        progress.Hp = research.Hp * progress.Level;
    }
}
