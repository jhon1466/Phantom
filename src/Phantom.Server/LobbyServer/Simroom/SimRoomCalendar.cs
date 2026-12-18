using Phantom.Server.Data;
using Google.Protobuf.WellKnownTypes;

namespace Phantom.Server.LobbyServer.Simroom;

internal static class SimRoomCalendar
{
    public static NetSimRoomOverclockSeasonData GetActive(IConfiguration configuration, DateTimeOffset now)
    {
        foreach (var window in configuration.GetSection("SimulationRoom:OverclockSeasons").GetChildren())
        {
            if (!int.TryParse(window["Season"], out int season) ||
                !GameData.Instance.SimulationRoomOcSeasonTable.ContainsKey(season) ||
                !DateTimeOffset.TryParse(window["StartsAt"], System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal, out var start) ||
                !DateTimeOffset.TryParse(window["EndsAt"], System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal, out var end) ||
                now < start || now >= end)
                continue;

            int weeks = int.TryParse(window["WeeksPerSubSeason"], out int configuredWeeks) && configuredWeeks > 0
                ? configuredWeeks : 2;
            int subSeason = 1 + (int)((now - start).TotalDays / (7d * weeks));
            return new NetSimRoomOverclockSeasonData
            {
                Season = season,
                SubSeason = subSeason,
                SeasonWeekCount = (int)Math.Ceiling((end - start).TotalDays / 7d),
                SeasonStartDate = Timestamp.FromDateTimeOffset(start),
                SeasonEndDate = Timestamp.FromDateTimeOffset(end),
                IsSeasonOpen = true
            };
        }
        // The lobby reads the dates even when Overclock is closed.
        return new NetSimRoomOverclockSeasonData
        {
            IsSeasonOpen = false,
            SeasonStartDate = Timestamp.FromDateTime(DateTime.UnixEpoch),
            SeasonEndDate = Timestamp.FromDateTime(DateTime.UnixEpoch)
        };
    }

    public static bool OptionsMatch(int season, IEnumerable<int> optionIds)
    {
        var data = GameData.Instance;
        var seasonRecord = data.SimulationRoomOcSeasonTable[season];
        var groupIds = data.SimulationRoomOcOptionGroupTable.Values
            .Where(group => group.SeasonGroup == seasonRecord.OptionGroupId || group.Id == seasonRecord.OptionGroupId)
            .Select(group => group.Id).ToHashSet();
        var used = new HashSet<int>();
        return optionIds.All(id => used.Add(id) && data.SimulationRoomOcOptionTable.TryGetValue(id, out var option) &&
            groupIds.Contains(option.GroupId));
    }
}
