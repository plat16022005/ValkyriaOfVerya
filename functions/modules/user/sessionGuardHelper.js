const crypto = require("crypto");

const SESSION_ID_REGEX = /^[a-zA-Z0-9_-]{12,64}$/;

/**
 * Chuẩn hóa và kiểm tra định dạng mã phiên đăng nhập do Client gửi lên.
 * @param {unknown} rawSessionId Giá trị thô từ request
 * @return {string} Chuỗi sessionId hợp lệ hoặc chuỗi rỗng nếu không hợp lệ
 */
function sanitizeSessionId(rawSessionId) {
  if (typeof rawSessionId !== "string") return "";
  const trimmed = rawSessionId.trim();
  if (!SESSION_ID_REGEX.test(trimmed)) return "";
  return trimmed;
}

/**
 * Trả về sessionId hợp lệ từ client nếu có, hoặc sinh mới ngẫu nhiên từ máy chủ.
 * @param {unknown} rawSessionId Giá trị sessionId client gửi lên
 * @return {string} sessionId 12-64 ký tự hợp lệ
 */
function resolveSessionId(rawSessionId) {
  const clean = sanitizeSessionId(rawSessionId);
  if (clean) return clean;
  return crypto.randomUUID().replace(/-/g, "");
}

/**
 * Chỉ cấp/ghi đè ActiveSessionId khi chính chủ tài khoản thao tác trên chính mình,
 * tránh việc Admin xem/khởi tạo hộ làm đá phiên chơi của người khác.
 * @param {string} callerUid UID người gọi từ Auth token
 * @param {string} targetUid UID đích của thao tác
 * @return {boolean} true nếu caller chính là chủ tài khoản
 */
function shouldClaimActiveSession(callerUid, targetUid) {
  if (!callerUid || !targetUid) return false;
  return String(callerUid) === String(targetUid);
}

module.exports = {
  SESSION_ID_REGEX,
  sanitizeSessionId,
  resolveSessionId,
  shouldClaimActiveSession,
};
