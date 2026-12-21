using Phantom.Server.Data;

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
        var cost = GameData.Instance.RecycleResearchLevels.Values.FirstOrDefault(row =>
            row.RecycleType == research.RecycleType && row.RecycleSubType == research.RecycleSubType &&
            row.RecycleLevel == progress.Level);
        if (cost == null || cost.ItemValue <= 0)
            return null;

        int targetLevel = progress.Level + 1;
        int requiredSynchroLevel = GetRequiredSynchroLevel(research.RecycleType, targetLevel, cost.LimitSynchroLevel);
        if (user.GetSynchroLevel() < requiredSynchroLevel)
            return null;

        var item = user.Items.FirstOrDefault(entry => entry.ItemType == cost.ItemId && entry.Count >= cost.ItemValue &&
            (requiredStack == null || entry == requiredStack));
        if (item == null)
            return null;

        item.Count -= cost.ItemValue;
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
