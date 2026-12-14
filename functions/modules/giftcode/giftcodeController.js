const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {resolveShard} = require("../shared/serverGuard");
const {recordPlayerActivityInTx} = require("../shared/playerLogger");
const {trackGameplayEvent} = require("../analytics/analyticsTracker");

const GIFTCODE_RE = /^[A-Z0-9_-]{4,32}$/;
const ITEM_ID_RE = /^[A-Za-z0-9_-]{1,80}$/;

/**
 * Bắt buộc người gọi phải đăng nhập Firebase Auth và trả về UID thật.
 * @param {object} request Yêu cầu Callable
 * @param {string} label Mô tả hành động
 * @return {string} UID người chơi
 */
function requireUid(request, label) {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError(
        "unauthenticated",
        `Yêu cầu đăng nhập trước khi ${label}.`,
    );
  }
  return request.auth.uid;
}

/**
 * Chuẩn hóa số nguyên trong khoảng [min, max].
 * @param {*} raw Giá trị thô
 * @param {number} min Cận dưới
 * @param {number} max Cận trên
 * @param {number} fallback Giá trị dự phòng
 * @return {number} Số nguyên đã kẹp
 */
function clampInt(raw, min, max, fallback) {
  const n = Number(raw);
  if (!Number.isFinite(n)) return fallback;
  return Math.max(min, Math.min(max, Math.trunc(n)));
}

/**
 * Kiểm tra chuỗi thời gian ISO 8601 đã bắt đầu hay chưa.
 * @param {string} startsAt Chuỗi ISO 8601
 * @param {number} nowMs Thời gian hiện tại (ms)
 * @return {boolean} true nếu chưa tới giờ mở
 */
function isNotStartedYet(startsAt, nowMs) {
  if (!startsAt || typeof startsAt !== "string" || !startsAt.trim()) {
    return false;
  }
  const ts = Date.parse(startsAt.trim());
  return !Number.isNaN(ts) && ts > nowMs;
}

/**
 * Kiểm tra chuỗi thời gian ISO 8601 đã hết hạn hay chưa.
 * @param {string} expiresAt Chuỗi ISO 8601
 * @param {number} nowMs Thời gian hiện tại (ms)
 * @return {boolean} true nếu đã hết hạn
 */
function isExpired(expiresAt, nowMs) {
  if (!expiresAt || typeof expiresAt !== "string" || !expiresAt.trim()) {
    return false;
  }
  const ts = Date.parse(expiresAt.trim());
  return !Number.isNaN(ts) && ts <= nowMs;
}

/**
 * Kiểm tra máy chủ hiện tại có nằm trong danh sách AllowedServers của Giftcode hay không.
 * @param {Array} allowedServers Danh sách server được phép (VD: ["ALL"] hoặc ["server-1"])
 * @param {string} serverId Mã server hiện tại
 * @return {boolean}
 */
function isServerAllowed(allowedServers, serverId) {
  if (!Array.isArray(allowedServers) || allowedServers.length === 0) {
    return true;
  }
  const target = String(serverId || "").trim().toLowerCase();
  for (let i = 0; i < allowedServers.length; i++) {
    const entry = String(allowedServers[i] || "").trim().toLowerCase();
    if (entry === "all" || entry === "*" || entry === target) {
      return true;
    }
  }
  return false;
}

/**
 * Chuẩn hóa cấu trúc phần thưởng (Rewards) của Giftcode.
 * @param {*} raw Dữ liệu Rewards thô
 * @return {{Gold: number, Gems: number, Energy: number, Items: Array}}
 */
function normalizeRewards(raw) {
  const obj = raw && typeof raw === "object" ? raw : {};
  const gold = clampInt(obj.Gold, 0, 1000000000, 0);
  const gems = clampInt(obj.Gems, 0, 10000000, 0);
  const energy = clampInt(obj.Energy, 0, 100000, 0);
  const rawItems = Array.isArray(obj.Items) ? obj.Items : [];

  const items = [];
  for (let i = 0; i < rawItems.length; i++) {
    const it = rawItems[i];
    if (!it || typeof it !== "object") continue;
    const itemId = typeof it.ItemId === "string" ? it.ItemId.trim() : "";
    if (!itemId || !ITEM_ID_RE.test(itemId)) continue;
    const quantity = clampInt(it.Quantity, 1, 999999, 1);
    const rarity = clampInt(it.Rarity, 0, 4, 0);
    const itemName =
      typeof it.ItemName === "string" && it.ItemName.trim() ?
        it.ItemName.trim().slice(0, 120) :
        itemId;
    items.push({
      ItemId: itemId,
      ItemName: itemName,
      Quantity: quantity,
      Rarity: rarity,
    });
  }

  return {
    Gold: gold,
    Gems: gems,
    Energy: energy,
    Items: items,
  };
}

/**
 * Kiểm tra xem bộ phần thưởng có chứa bất kỳ tiền tệ hoặc vật phẩm nào không.
 * @param {{Gold: number, Gems: number, Energy: number, Items: Array}} rewards
 * @return {boolean}
 */
function computeHasRewards(rewards) {
  if (!rewards) return false;
  return (
    rewards.Gold > 0 ||
    rewards.Gems > 0 ||
    rewards.Energy > 0 ||
    (Array.isArray(rewards.Items) && rewards.Items.length > 0)
  );
}

/**
 * Đổi mã quà tặng (Giftcode) từ Master DB (default)/Giftcodes/{code},
 * ghi lịch sử vào Giftcodes/{code}/Redemptions/{serverId}_{uid} và gửi thư cá nhân
 * kèm phần thưởng vào Users/{uid}/Mailbox/{mailId} tại Server Shard hiện tại.
 * Payload: { serverId: "server-1", code: "CODETANTHU" }
 */
exports.redeemGiftcode = onCallSecure("redeemGiftcode", async (request) => {
  const callerUid = requireUid(request, "nhập mã Giftcode");
  const data = request.data || {};
  const rawCode = typeof data.code === "string" ? data.code.trim().toUpperCase() : "";

  if (!rawCode || !GIFTCODE_RE.test(rawCode)) {
    throw new HttpsError(
        "invalid-argument",
        "Mã Giftcode không hợp lệ (gồm 4 - 32 ký tự chữ hoặc số).",
    );
  }

  const {serverId, shardDb} = await resolveShard(data.serverId);
  const defaultDb = admin.firestore();

  const redemptionDocId = `${serverId}_${callerUid}`;
  const giftcodeRef = defaultDb.collection("Giftcodes").doc(rawCode);
  const redemptionRef = giftcodeRef.collection("Redemptions").doc(redemptionDocId);
  const legacyRedemptionRef = giftcodeRef.collection("Redemptions").doc(callerUid);
  const masterUserRef = defaultDb.collection("Users").doc(callerUid);

  const shardUserRef = shardDb.collection("Users").doc(callerUid);
  const userDataCol = shardUserRef.collection("UserData");
  const profileRef = userDataCol.doc("Profile");
  const giftcodeStateRef = userDataCol.doc("GiftcodeState");

  const [preGiftcodeSnap, preProfileSnap, preMasterUserSnap] = await Promise.all([
    giftcodeRef.get(),
    profileRef.get().catch(() => null),
    masterUserRef.get().catch(() => null),
  ]);

  if (!preGiftcodeSnap.exists) {
    throw new HttpsError(
        "not-found",
        "Mã Giftcode không tồn tại hoặc không chính xác.",
    );
  }

  const profileData = (preProfileSnap && preProfileSnap.exists && preProfileSnap.data()) || {};
  const masterUserData = (preMasterUserSnap && preMasterUserSnap.exists && preMasterUserSnap.data()) || {};
  const inGameName = String(profileData.InGameName || masterUserData.Username || "Chỉ Huy").trim();
  const username = String(masterUserData.Username || inGameName).trim();
  const email = String(
      (request.auth.token && request.auth.token.email) ||
      masterUserData.Email ||
      "",
  ).trim();

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();

  let reservedInfo = null;

  try {
    // Bước 1: Transaction nguyên tử trên Master DB "(default)" để kiểm tra điều kiện và khóa lượt nhập mã theo từng server
    reservedInfo = await defaultDb.runTransaction(async (tx) => {
      const [gcSnap, redSnap, legacyRedSnap] = await Promise.all([
        tx.get(giftcodeRef),
        tx.get(redemptionRef),
        tx.get(legacyRedemptionRef),
      ]);

      if (!gcSnap.exists) {
        throw new HttpsError(
            "not-found",
            "Mã Giftcode không tồn tại hoặc không chính xác.",
        );
      }

      const gc = gcSnap.data() || {};
      if (gc.IsActive !== true) {
        throw new HttpsError(
            "failed-precondition",
            "Mã Giftcode này hiện đã tạm khóa hoặc ngừng hoạt động.",
        );
      }

      if (isNotStartedYet(gc.StartsAt, nowMs)) {
        throw new HttpsError(
            "failed-precondition",
            "Mã Giftcode này chưa đến thời gian có hiệu lực.",
        );
      }

      if (isExpired(gc.ExpiresAt, nowMs)) {
        throw new HttpsError(
            "failed-precondition",
            "Mã Giftcode này đã hết hạn sử dụng.",
        );
      }

      if (!isServerAllowed(gc.AllowedServers, serverId)) {
        throw new HttpsError(
            "failed-precondition",
            "Mã Giftcode này không áp dụng cho máy chủ hiện tại.",
        );
      }

      const codeType = String(gc.CodeType || "COMMON").trim().toUpperCase();
      const maxRedemptions = clampInt(gc.MaxRedemptions, 0, 10000000, 0);
      const currentRedemptions = clampInt(gc.CurrentRedemptions, 0, 10000000, 0);
      const maxPerUser = clampInt(gc.MaxPerUser, 1, 100, 1);

      let prevRedData = redSnap.exists ? (redSnap.data() || {}) : null;
      let migratedLegacyServerId = "";

      // Tự động tương thích và chuyển đổi bản ghi cũ có docId chỉ là {uid} sang định dạng {serverId}_{uid}
      if (legacyRedSnap.exists) {
        const legacyData = legacyRedSnap.data() || {};
        const legacyServerId = String(legacyData.ServerId || "").trim().toLowerCase();
        if (legacyServerId === serverId) {
          if (!prevRedData) {
            prevRedData = legacyData;
          }
          migratedLegacyServerId = legacyServerId;
        } else if (legacyServerId) {
          const legacyTargetRef = giftcodeRef
              .collection("Redemptions")
              .doc(`${legacyServerId}_${callerUid}`);
          tx.set(
              legacyTargetRef,
              {
                ...legacyData,
                RedemptionId: `${legacyServerId}_${callerUid}`,
              },
              {merge: true},
          );
          tx.delete(legacyRedemptionRef);
        }
      }

      const prevUserCount = prevRedData ?
        clampInt(prevRedData.RedeemCount, 1, 1000, 1) : 0;

      if (prevUserCount >= maxPerUser) {
        throw new HttpsError(
            "already-exists",
            "Nhân vật tại máy chủ này đã nhận phần thưởng từ mã Giftcode này rồi.",
        );
      }

      if (codeType === "SINGLE_USE" && currentRedemptions >= 1) {
        throw new HttpsError(
            "failed-precondition",
            "Mã Giftcode dùng 1 lần này đã được sử dụng.",
        );
      }

      if (maxRedemptions > 0 && currentRedemptions >= maxRedemptions) {
        throw new HttpsError(
            "failed-precondition",
            "Mã Giftcode này đã hết số lượt nhập tối đa.",
        );
      }

      const rewards = normalizeRewards(gc.Rewards);
      const nextTotalRedemptions = currentRedemptions + 1;
      const nextUserRedeemCount = prevUserCount + 1;
      const title = typeof gc.Title === "string" && gc.Title.trim() ?
        gc.Title.trim() : rawCode;
      const description = typeof gc.Description === "string" && gc.Description.trim() ?
        gc.Description.trim() : "";

      tx.update(giftcodeRef, {
        CurrentRedemptions: nextTotalRedemptions,
        UpdatedAt: nowIso,
      });

      if (migratedLegacyServerId === serverId) {
        tx.delete(legacyRedemptionRef);
      }

      tx.set(
          redemptionRef,
          {
            RedemptionId: redemptionDocId,
            Code: rawCode,
            Title: title,
            CodeType: codeType,
            CampaignCategory: String(gc.CampaignCategory || "OTHER"),
            CampaignName: String(gc.CampaignName || ""),
            UserId: callerUid,
            Uid: callerUid,
            Username: username,
            InGameName: inGameName,
            PlayerName: inGameName,
            Email: email,
            ServerId: serverId,
            RedeemCount: nextUserRedeemCount,
            Rewards: rewards,
            DeliveryMethod: "MAILBOX",
            RedeemedAt: nowIso,
            CreatedAt: (prevRedData && prevRedData.CreatedAt) || nowIso,
            UpdatedAt: nowIso,
          },
          {merge: true},
      );

      return {
        code: rawCode,
        title,
        description,
        codeType,
        rewards,
        prevUserCount,
        nextUserRedeemCount,
        nextTotalRedemptions,
      };
    });

    // Bước 2: Gửi thư cá nhân kèm phần thưởng vào Hộp thư (Users/{uid}/Mailbox/{mailId}) trên Shard DB
    const mailId = `GC_${rawCode}_${reservedInfo.nextUserRedeemCount}_${nowMs}`;
    const mailRef = shardUserRef.collection("Mailbox").doc(mailId);
    const hasRewards = computeHasRewards(reservedInfo.rewards);

    const mailTitle = reservedInfo.title && reservedInfo.title !== rawCode ?
      `Quà Giftcode: ${reservedInfo.title}` :
      `Quà Giftcode: ${rawCode}`;

    const mailContentLines = [
      `Chúc mừng Chỉ Huy ${inGameName} đã kích hoạt thành công mã quà tặng ${rawCode}.`,
    ];
    if (reservedInfo.description) {
      mailContentLines.push(reservedInfo.description);
    }
    mailContentLines.push("Hãy bấm Nhận thưởng ở bên dưới để thu thập vật phẩm vào túi đồ.");
    const mailContent = mailContentLines.join("\n\n");

    let shardTxResult;
    try {
      shardTxResult = await shardDb.runTransaction(async (tx) => {
        const mailDocument = {
          MailId: mailId,
          ServerId: serverId,
          Type: "personal",
          Category: "REWARD",
          Title: mailTitle,
          Content: mailContent,
          SenderName: "Hội Đồng Veyra",
          ReceiverId: callerUid,
          ReceiverName: inGameName,
          HasRewards: hasRewards,
          Rewards: reservedInfo.rewards,
          ReferenceTicketId: `GIFTCODE_${rawCode}`,
          Status: "SENT",
          IsRead: false,
          IsClaimed: false,
          ClaimedAt: "",
          ExpiresAt: "",
          CreatedAt: nowIso,
          UpdatedAt: nowIso,
        };

        tx.set(mailRef, mailDocument);
        tx.set(
            giftcodeStateRef,
            {
              [rawCode]: {
                Code: rawCode,
                Title: reservedInfo.title,
                RedeemCount: reservedInfo.nextUserRedeemCount,
                MailId: mailId,
                RedeemedAt: nowIso,
              },
            },
            {merge: true},
        );

        recordPlayerActivityInTx(tx, shardDb, callerUid, {
          serverId,
          category: "GIFTCODE",
          action: "REDEEM_GIFTCODE",
          summary:
            `Nhập mã Giftcode '${rawCode}' (${reservedInfo.title}) -> ` +
            `Đã gửi quà qua Hộp thư (${mailId})`,
          itemsDelta: {
            Consumed: [],
            Rewarded: reservedInfo.rewards.Items,
          },
          metadata: {
            code: rawCode,
            title: reservedInfo.title,
            codeType: reservedInfo.codeType,
            mailId,
            redeemCount: reservedInfo.nextUserRedeemCount,
            rewards: reservedInfo.rewards,
          },
          createdAt: nowIso,
        });

        return {
          code: rawCode,
          title: reservedInfo.title,
          mailId,
          deliveredViaMail: true,
          serverId,
          redeemedAt: nowIso,
          rewards: reservedInfo.rewards,
        };
      });
    } catch (shardErr) {
      // Hoàn tác lượt đếm trên Master DB nếu ghi Shard gặp sự cố
      await defaultDb.runTransaction(async (rollbackTx) => {
        const gcSnap = await rollbackTx.get(giftcodeRef);
        if (gcSnap.exists) {
          const cur = clampInt((gcSnap.data() || {}).CurrentRedemptions, 0, 10000000, 1);
          rollbackTx.update(giftcodeRef, {
            CurrentRedemptions: Math.max(0, cur - 1),
          });
        }
        if (reservedInfo.prevUserCount <= 0) {
          rollbackTx.delete(redemptionRef);
        } else {
          rollbackTx.set(
              redemptionRef,
              {RedeemCount: reservedInfo.prevUserCount},
              {merge: true},
          );
        }
      }).catch((rbErr) => {
        logger.error(`[redeemGiftcode] Lỗi hoàn tác Master DB cho mã ${rawCode}: ${rbErr.message}`);
      });
      throw shardErr;
    }

    await trackGameplayEvent({
      uid: callerUid,
      serverId,
      category: "GIFTCODE",
      action: "REDEEM_GIFTCODE",
      metadata: {
        code: rawCode,
      },
    });

    logger.info(
        `[redeemGiftcode] UID ${callerUid} (${serverId}) nhập thành công mã '${rawCode}', đã gửi thư '${mailId}'`,
    );

    return {
      success: true,
      message: `Nhập mã ${rawCode} thành công! Phần thưởng đã được gửi vào Hộp thư của bạn.`,
      data: shardTxResult,
    };
  } catch (err) {
    logger.error(`[redeemGiftcode] Lỗi (${rawCode}): ${err.message}`);
    if (err instanceof HttpsError) throw err;
    throw new HttpsError("internal", err.message || "Lỗi xử lý mã Giftcode.");
  }
});

exports._test = {
  GIFTCODE_RE,
  ITEM_ID_RE,
  clampInt,
  isNotStartedYet,
  isExpired,
  isServerAllowed,
};
