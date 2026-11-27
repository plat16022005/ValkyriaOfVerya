using System;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// [Service] Tầng nghiệp vụ xử lý kiểm tra định dạng mã quà tặng (Giftcode),
/// điều phối gọi <see cref="IGiftcodeRepository"/> và phát sự kiện khi nhận quà thành công.
/// </summary>
public class GiftcodeService
{
    private static GiftcodeService instance;
    public static GiftcodeService Instance => instance ?? (instance = new GiftcodeService());

    private static readonly Regex GiftcodeFormatRegex = new Regex(@"^[A-Z0-9_-]{4,32}$", RegexOptions.Compiled);

    private readonly IGiftcodeRepository repository;
    private bool isRedeemInFlight;

    public bool IsRedeemInFlight => isRedeemInFlight;

    /// <summary>Sự kiện phát ra mỗi khi người chơi nhập mã Giftcode thành công.</summary>
    public event Action<GiftcodeRedeemOutcome> OnGiftcodeRedeemed;

    public GiftcodeService() : this(GiftcodeRepository.Instance)
    {
    }

    public GiftcodeService(IGiftcodeRepository customRepository)
    {
        repository = customRepository ?? GiftcodeRepository.Instance;
    }

    /// <summary>
    /// Kiểm tra và gửi yêu cầu nhập mã Giftcode lên Cloud Function redeemGiftcode.
    /// </summary>
    public void RedeemGiftcode(
        string rawInputCode,
        Action<GiftcodeRedeemOutcome> onSuccess,
        Action<string> onFailure)
    {
        if (isRedeemInFlight)
        {
            onFailure?.Invoke("Đang xử lý yêu cầu trước đó, vui lòng chờ giây lát.");
            return;
        }

        string trimmed = (rawInputCode ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(trimmed))
        {
            onFailure?.Invoke("Vui lòng nhập mã Giftcode.");
            return;
        }

        if (!GiftcodeFormatRegex.IsMatch(trimmed))
        {
            onFailure?.Invoke("Mã Giftcode không hợp lệ (gồm 4 - 32 ký tự chữ hoặc số, không chứa khoảng trắng).");
            return;
        }

        string serverId = PlayerSessionManager.Instance != null &&
                          !string.IsNullOrWhiteSpace(PlayerSessionManager.Instance.CurrentServerId)
            ? PlayerSessionManager.Instance.CurrentServerId.Trim().ToLowerInvariant()
            : "server-1";

        isRedeemInFlight = true;

        repository.RedeemGiftcode(
            serverId,
            trimmed,
            onSuccess: outcome =>
            {
                isRedeemInFlight = false;
                OnGiftcodeRedeemed?.Invoke(outcome);
                onSuccess?.Invoke(outcome);
            },
            onFailure: err =>
            {
                isRedeemInFlight = false;
                string friendlyError = NormalizeErrorMessage(err);
                Debug.LogWarning($"[GiftcodeService] Đổi mã Giftcode '{trimmed}' thất bại: {friendlyError}");
                onFailure?.Invoke(friendlyError);
            });
    }

    private static string NormalizeErrorMessage(string rawError)
    {
        if (string.IsNullOrWhiteSpace(rawError))
        {
            return "Không thể đổi mã Giftcode lúc này. Vui lòng thử lại sau.";
        }

        string msg = rawError.Trim();
        int colonIdx = msg.IndexOf(':');
        if (colonIdx > 0 && colonIdx < 32)
        {
            string prefix = msg.Substring(0, colonIdx).Trim().ToUpperInvariant();
            if (prefix == "NOT_FOUND" ||
                prefix == "ALREADY_EXISTS" ||
                prefix == "FAILED_PRECONDITION" ||
                prefix == "INVALID_ARGUMENT" ||
                prefix == "UNAUTHENTICATED" ||
                prefix == "PERMISSION_DENIED" ||
                prefix == "INTERNAL")
            {
                msg = msg.Substring(colonIdx + 1).Trim();
            }
        }

        return msg;
    }
}
