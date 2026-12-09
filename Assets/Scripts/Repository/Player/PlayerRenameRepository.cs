using System;
using UnityEngine;

/// <summary>
/// [Repository] Gọi Cloud Function <c>setPlayerInGameName</c> để lưu <c>InGameName</c>
/// và tăng <c>RenameCount</c> tại <c>Users/{uid}/UserData/Profile</c>.
/// </summary>
public class PlayerRenameRepository
{
    private static PlayerRenameRepository instance;
    public static PlayerRenameRepository Instance => instance ?? (instance = new PlayerRenameRepository());

    [Serializable]
    private class SetNamePayload
    {
        public string serverId;
        public string inGameName;
    }

    [Serializable]
    private class SetNameResponse
    {
        public bool success;
        public string inGameName;
        public int renameCount;
    }

    public void SetPlayerInGameName(
        string serverId,
        string inGameName,
        Action<string, int> onSuccess,
        Action<string> onFailure)
    {
        string payload = JsonUtility.ToJson(new SetNamePayload
        {
            serverId = string.IsNullOrWhiteSpace(serverId) ? "server-1" : serverId.Trim().ToLowerInvariant(),
            inGameName = (inGameName ?? "").Trim(),
        });

        FirebaseFunctionsCaller.CallFunction(
            "setPlayerInGameName",
            payload,
            onSuccess: json =>
            {
                string savedName = (inGameName ?? "").Trim();
                int renameCount = 1;

                if (!string.IsNullOrWhiteSpace(json))
                {
                    try
                    {
                        var resp = JsonUtility.FromJson<SetNameResponse>(json);
                        if (resp != null)
                        {
                            if (!string.IsNullOrWhiteSpace(resp.inGameName))
                            {
                                savedName = resp.inGameName.Trim();
                            }
                            if (resp.renameCount > 0)
                            {
                                renameCount = resp.renameCount;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[PlayerRenameRepository] Không parse được JSON trả về: {ex.Message}");
                    }
                }

                onSuccess?.Invoke(savedName, renameCount);
            },
            onFailure: err =>
            {
                onFailure?.Invoke(string.IsNullOrWhiteSpace(err) ? "Không thể lưu tên nhân vật." : err);
            });
    }
}
