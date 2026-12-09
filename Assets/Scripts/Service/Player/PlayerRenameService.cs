using System;
using UnityEngine;

/// <summary>
/// [Service] Kiểm tra tính hợp lệ và cập nhật tên nhân vật (<c>InGameName</c> + <c>RenameCount</c>)
/// đồng thời đồng bộ vào <see cref="PlayerDataManager"/> để toàn bộ UI cập nhật tức thì.
/// </summary>
public class PlayerRenameService
{
    public const int MinNameLength = 2;
    public const int MaxNameLength = 16;

    private static PlayerRenameService instance;
    public static PlayerRenameService Instance => instance ?? (instance = new PlayerRenameService());

    public bool ValidateName(string rawName, out string cleanName, out string errorMessage)
    {
        cleanName = string.IsNullOrWhiteSpace(rawName) ? "" : rawName.Trim();

        if (cleanName.Length < MinNameLength || cleanName.Length > MaxNameLength)
        {
            errorMessage = $"Tên phải từ {MinNameLength} đến {MaxNameLength} ký tự.";
            return false;
        }

        for (int i = 0; i < cleanName.Length; i++)
        {
            char c = cleanName[i];
            if (c == '<' || c == '>' || c == '{' || c == '}' || c == '\r' || c == '\n' || c == '\t')
            {
                errorMessage = "Tên không được chứa ký tự đặc biệt < > { }.";
                return false;
            }
        }

        errorMessage = "";
        return true;
    }

    public void SetPlayerInGameName(string rawName, Action<string> onSuccess, Action<string> onFailure)
    {
        if (!ValidateName(rawName, out string cleanName, out string errorMessage))
        {
            onFailure?.Invoke(errorMessage);
            return;
        }

        string serverId = PlayerSessionManager.Instance != null &&
                          !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId.Trim().ToLowerInvariant()
            : "server-1";

        PlayerRenameRepository.Instance.SetPlayerInGameName(
            serverId,
            cleanName,
            onSuccess: (savedName, renameCount) =>
            {
                var mgr = PlayerDataManager.Instance;
                if (mgr != null && mgr.Profile != null)
                {
                    mgr.Profile.InGameName = savedName;
                    mgr.Profile.RenameCount = renameCount;
                    mgr.ApplyProfile(mgr.Profile);
                }

                onSuccess?.Invoke(savedName);
            },
            onFailure: err => onFailure?.Invoke(err));
    }
}
