const {HttpsError} = require("firebase-functions/v2/https");
const admin = require("firebase-admin");
const {getFirestore} = require("firebase-admin/firestore");

const DEFAULT_SERVER_ID = "server-1";
const CACHE_TTL_MS = 60 * 1000;

let cachedServerIds = null;
let cachedAt = 0;

/**
 * Đọc danh sách server hợp lệ từ GameConfig/ServerList (Database default).
 * Kết quả được cache 60 giây để giảm số lần đọc.
 * @return {Promise<Set<string>>} Tập serverId hợp lệ
 */
async function getValidServerIds() {
  const now = Date.now();
  if (cachedServerIds && now - cachedAt < CACHE_TTL_MS) {
    return cachedServerIds;
  }

  const snap = await admin.firestore()
      .collection("GameConfig").doc("ServerList").get();
  const ids = new Set();
  if (snap.exists) {
    const data = snap.data() || {};
    for (const [key, value] of Object.entries(data)) {
      if (value && typeof value === "object") ids.add(key);
    }
  }

  cachedServerIds = ids;
  cachedAt = now;
  return ids;
}

/**
 * Chuẩn hóa & xác thực serverId do client gửi lên.
 * Chỉ chấp nhận server có trong GameConfig/ServerList (chặn "(default)").
 * @param {*} rawServerId serverId client gửi (có thể rỗng)
 * @return {Promise<string>} serverId hợp lệ
 */
async function assertValidServerId(rawServerId) {
  const serverId = String(rawServerId || DEFAULT_SERVER_ID).trim() ||
    DEFAULT_SERVER_ID;

  if (!/^[a-z0-9-]+$/.test(serverId)) {
    throw new HttpsError("invalid-argument", "serverId không hợp lệ.");
  }

  const valid = await getValidServerIds();
  if (!valid.has(serverId)) {
    throw new HttpsError(
        "invalid-argument",
        `Máy chủ '${serverId}' không tồn tại.`,
    );
  }
  return serverId;
}

/**
 * Xác thực serverId rồi trả về Firestore instance của shard tương ứng.
 * @param {*} rawServerId serverId client gửi
 * @return {Promise<{serverId: string, shardDb: object}>} Shard DB
 */
async function resolveShard(rawServerId) {
  const serverId = await assertValidServerId(rawServerId);
  return {serverId, shardDb: getFirestore(serverId)};
}

module.exports = {
  DEFAULT_SERVER_ID,
  getValidServerIds,
  assertValidServerId,
  resolveShard,
};
