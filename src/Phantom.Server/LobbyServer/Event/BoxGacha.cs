using Phantom.Server.Data;
using Phantom.Server.Database;
using Phantom.Server.Utils;
using System.Security.Cryptography;

namespace Phantom.Server.LobbyServer.Event;

internal static class BoxGacha
{
    internal static ResGetEventBoxGacha Get(User user, int eventId)
    {
        lock (user)
        {
            var response = new ResGetEventBoxGacha();
            if (!GameData.Instance.EventBoxGachaTable.Values.Any(x => x.EventId == eventId))
                return response;
            var state = State(user, eventId);
            response.GachaCount = state.BoxRewardOrders.Count;
            response.RewardOrders.AddRange(state.BoxRewardOrders);
            return response;
        }
    }

    private static EventData State(User user, int eventId)
    {
        if (!user.EventInfo.TryGetValue(eventId, out var state))
            user.EventInfo[eventId] = state = new EventData();
        return state;
    }

    internal static ResExecuteEventBoxGacha Execute(User user, int eventId, int currentCount)
    {
        lock (user)
        {
            var data = GameData.Instance;
            var response = new ResExecuteEventBoxGacha { Reward = new NetRewardData() };
            var box = data.EventBoxGachaTable.Values.FirstOrDefault(x => x.EventId == eventId);
            if (box == null)
                return response;
            var state = State(user, eventId);
            // CurrentCount is the number of draws already made, including zero for the first draw.
            if (currentCount != state.BoxRewardOrders.Count)
            {
                response.RewardOrders.AddRange(state.BoxRewardOrders);
                return response;
            }
            var rewards = data.EventBoxGachaRewardTable.Values
                .Where(x => x.Group == box.GachaRewardGroup && !state.BoxRewardOrders.Contains(x.Order)).ToList();
            var prices = data.EventBoxGachaPriceTable.Values.Where(x => x.Group == box.PriceGroup);
            var rates = data.EventBoxGachaProbTable.Values.Where(x => x.Group == box.ProbGroup);
            int priceCount = currentCount + (prices.Any(x => x.Count == 0) ? 0 : 1);
            int rateCount = currentCount + (rates.Any(x => x.Count == 0) ? 0 : 1);
            var price = prices
                .FirstOrDefault(x => x.Count == priceCount);
            var probabilities = rates
                .Where(x => x.Count == rateCount && x.Rate > 0)
                .Where(x => rewards.Any(r => r.Order == x.Order)).ToList();
            if (price == null || probabilities.Count == 0 || price.ItemCount < 0)
                return response;
            var ticketStacks = user.Items
                .Where(x => x.ItemType == price.ItemId && x.Count > 0)
                .OrderByDescending(x => x.Count).ToList();
            var freeTicket = box.FreeTicketItemId > 0
                ? user.Items.FirstOrDefault(x => x.ItemType == box.FreeTicketItemId) : null;
            int freeCost = Math.Min(price.ItemCount, Math.Max(0, freeTicket?.Count ?? 0));
            int paidCost = price.ItemCount - freeCost;
            bool currency = price.ItemType == RewardType.Currency;
            if (paidCost > 0 && (currency
                ? user.GetCurrencyVal((CurrencyType)price.ItemId) < paidCost
                : ticketStacks.Sum(x => (long)x.Count) < paidCost + (freeTicket?.ItemType == price.ItemId ? freeCost : 0)))
                return response;
            long total = probabilities.Sum(x => (long)x.Rate);
            long roll = RandomNumberGenerator.GetInt32(0, checked((int)total));
            var selected = probabilities[0];
            foreach (var probability in probabilities)
            {
                selected = probability;
                roll -= probability.Rate;
                if (roll < 0) break;
            }
            var reward = rewards.Single(x => x.Order == selected.Order);
            if (freeCost > 0)
            {
                user.RemoveItemBySerialNumber(freeTicket!.Isn, freeCost);
                response.FreeTicket = new NetUserRedeemData
                {
                    RedeemId = freeTicket.Isn, Tid = freeTicket.ItemType, Count = freeTicket.Count
                };
            }
            var responseReward = new NetRewardData();
            if (paidCost > 0 && currency)
                user.SubtractCurrency((CurrencyType)price.ItemId, paidCost);
            else if (paidCost > 0)
            {
                int remainingCost = paidCost;
                foreach (var stack in ticketStacks)
                {
                    int spent = Math.Min(remainingCost, stack.Count);
                    if (spent == 0)
                        continue;
                    user.RemoveItemBySerialNumber(stack.Isn, spent);
                    var updated = NetUtils.ToNet(stack);
                    if (response.Ticket == null)
                        response.Ticket = updated;
                    else
                        responseReward.UserItems.Add(updated);
                    remainingCost -= spent;
                    if (remainingCost == 0)
                        break;
                }
            }
            RewardUtils.AddSingleObject(user, ref responseReward, reward.ItemId, reward.ItemType, reward.ItemCount);
            state.BoxRewardOrders.Add(reward.Order);
            response.Reward = responseReward;
            response.RewardOrders.AddRange(state.BoxRewardOrders);

            JsonDb.Save();
            return response;
        }
    }
}
