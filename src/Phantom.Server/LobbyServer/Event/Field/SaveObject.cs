using Phantom.Server.Data;
using Phantom.Server.Database;

namespace Phantom.Server.LobbyServer.Event.Field;

[GameRequest("/event/field/saveobject")]
public class SaveObject : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSaveEventFieldNonResettableFieldObject>();
        var user = GetUser();
        lock (user)
        {
            var map = GameData.Instance.EventFieldTable.Values.FirstOrDefault(x => x.EventId == req.EventId);
            if (map?.FieldDesignMap != null)
            {
                if (!user.FieldInfoNew.TryGetValue(map.FieldDesignMap, out var state))
                    user.FieldInfoNew[map.FieldDesignMap] = state = new FieldInfoNew();
                foreach (var item in req.FieldObjects)
                {
                    var old = state.CompletedObjects.FindIndex(x => x.PositionId == item.PositionId && x.Type == item.Type);
                    if (old >= 0)
                        state.CompletedObjects[old] = item.Clone();
                    else
                        state.CompletedObjects.Add(item.Clone());
                }
                JsonDb.Save();
            }
        }
        await WriteDataAsync(new ResSaveEventFieldNonResettableFieldObject());
    }
}
