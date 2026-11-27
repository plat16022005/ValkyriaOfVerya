using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [Repository] Tầng giao tiếp với Cloud Function redeemGiftcode và đồng bộ trực tiếp
/// Wallet, Inventory, Equipments trả về từ Server vào PlayerDataManager.
/// </summary>
public class GiftcodeRepository : IGiftcodeRepository
{
    private static GiftcodeRepository instance;
    public static GiftcodeRepository Instance => instance ?? (instance = new GiftcodeRepository());

    [Serializable]
    private class RedeemGiftcodePayload
    {
        public string serverId;
        public string code;
    }

    public void RedeemGiftcode(
        string serverId,
        string code,
        Action<GiftcodeRedeemOutcome> onSuccess,
        Action<string> onFailure)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            onFailure?.Invoke("Vui lòng nhập mã Giftcode.");
            return;
        }

        string normalizedCode = code.Trim().ToUpperInvariant();
        string normalizedServer = string.IsNullOrWhiteSpace(serverId)
            ? "server-1"
            : serverId.Trim().ToLowerInvariant();

        string payload = JsonUtility.ToJson(new RedeemGiftcodePayload
        {
            serverId = normalizedServer,
            code = normalizedCode
        });

        FirebaseFunctionsCaller.CallFunction(
            "redeemGiftcode",
            payload,
            onSuccess: responseJson => ParseRedeemResponse(responseJson, normalizedCode, normalizedServer, onSuccess, onFailure),
            onFailure: err => onFailure?.Invoke(err));
    }

    private static void ParseRedeemResponse(
        string responseJson,
        string fallbackCode,
        string fallbackServerId,
        Action<GiftcodeRedeemOutcome> onSuccess,
        Action<string> onFailure)
    {
        try
        {
            var root = Valkyria.Utils.MiniJson.Deserialize(responseJson) as Dictionary<string, object>;
            if (root == null || !root.TryGetValue("result", out object resObj) || !(resObj is Dictionary<string, object> res))
            {
                onFailure?.Invoke("Phản hồi đổi mã Giftcode từ máy chủ không hợp lệ.");
                return;
            }

            var outcome = new GiftcodeRedeemOutcome
            {
                Success = SystemMailRewardItemData.TryGetBool(res, true, "success"),
                Message = SystemMailRewardItemData.TryGetString(res, "message"),
                Code = fallbackCode,
                ServerId = fallbackServerId
            };

            if (res.TryGetValue("data", out object dataObj) && dataObj is Dictionary<string, object> data)
            {
                string serverCode = SystemMailRewardItemData.TryGetString(data, "code", "Code");
                if (!string.IsNullOrWhiteSpace(serverCode))
                {
                    outcome.Code = serverCode.Trim().ToUpperInvariant();
                }

                outcome.Title = SystemMailRewardItemData.TryGetString(data, "title", "Title").Trim();
                outcome.MailId = SystemMailRewardItemData.TryGetString(data, "mailId", "MailId").Trim();
                outcome.DeliveredViaMail = SystemMailRewardItemData.TryGetBool(data, true, "deliveredViaMail", "DeliveredViaMail");
                outcome.RedeemedAt = SystemMailRewardItemData.TryGetString(data, "redeemedAt", "RedeemedAt").Trim();
                if (string.IsNullOrEmpty(outcome.RedeemedAt))
                {
                    outcome.RedeemedAt = DateTime.UtcNow.ToString("o");
                }

                if (data.TryGetValue("rewards", out object rewObj) && rewObj is IDictionary<string, object> rewDict)
                {
                    outcome.Rewards = SystemMailRewardsData.FromDictionary(rewDict);
                }

                // Làm mới Hộp thư ngay lập tức để bật chấm đỏ thông báo và hiển thị thư quà Giftcode
                MailService.Instance?.RefreshMailbox();

                // Đồng bộ ngay Wallet, Inventory, Equipments trả về từ Server vào PlayerDataManager
                var mgr = PlayerDataManager.Instance;
                if (mgr != null)
                {
                    if (data.TryGetValue("wallet", out object wObj) && wObj is IDictionary<string, object> wDict)
                    {
                        mgr.ApplyWallet(PlayerWalletDocument.FromDictionary(wDict));
                    }

                    if (data.TryGetValue("inventory", out object invObj) && invObj is IDictionary<string, object> invDict)
                    {
                        mgr.ApplyInventory(PlayerInventoryDocument.FromDictionary(invDict));
                        InventoryService.Instance?.NotifyInventoryChanged();
                    }

                    if (data.TryGetValue("createdEquipments", out object eqObj) &&
                        eqObj is IDictionary<string, object> eqDict &&
                        eqDict.Count > 0)
                    {
                        if (mgr.Equipments == null)
                        {
                            mgr.ApplyEquipments(PlayerEquipmentsDocument.FromDictionary(eqDict));
                        }
                        else
                        {
                            foreach (var kv in eqDict)
                            {
                                if (kv.Value is IDictionary<string, object> subEq)
                                {
                                    mgr.Equipments.Upsert(UserEquipmentData.FromDictionary(kv.Key, subEq));
                                }
                            }
                            mgr.ApplyEquipments(mgr.Equipments);
                        }
                        EquipmentService.Instance?.NotifyChanged();
                    }
                }
            }

            onSuccess?.Invoke(outcome);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[GiftcodeRepository] Lỗi phân giải phản hồi đổi mã Giftcode: {ex.Message}");
            onFailure?.Invoke(ex.Message);
        }
    }
}
