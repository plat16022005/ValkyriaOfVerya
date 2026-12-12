const {onCall, HttpsError} = require("firebase-functions/v2/https");
const logger = require("firebase-functions/logger");
const {enforceRateLimit} = require("./rateLimiter");

const MAX_PAYLOAD_BYTES = 128 * 1024;
const MAX_DEPTH = 12;
const MAX_NODES = 10000;
const FORBIDDEN_KEYS = new Set(["__proto__", "constructor", "prototype"]);

/**
 * Kiểm tra payload client gửi lên: kích thước, độ sâu, số node và các khóa
 * nguy hiểm (chống Prototype Pollution / payload khổng lồ gây tốn tài nguyên).
 * @param {*} data request.data
 */
function assertSafePayload(data) {
  if (data === undefined || data === null) return;
  if (typeof data !== "object" || Array.isArray(data)) {
    throw new HttpsError("invalid-argument", "Dữ liệu yêu cầu không hợp lệ.");
  }

  let serialized = "";
  try {
    serialized = JSON.stringify(data);
  } catch (err) {
    throw new HttpsError("invalid-argument", "Dữ liệu yêu cầu không hợp lệ.");
  }
  if (serialized.length > MAX_PAYLOAD_BYTES) {
    throw new HttpsError("invalid-argument", "Dữ liệu yêu cầu quá lớn.");
  }

  let nodes = 0;
  const stack = [{value: data, depth: 0}];
  while (stack.length > 0) {
    const {value, depth} = stack.pop();
    nodes++;
    if (nodes > MAX_NODES || depth > MAX_DEPTH) {
      throw new HttpsError("invalid-argument", "Cấu trúc dữ liệu yêu cầu quá phức tạp.");
    }
    if (value && typeof value === "object") {
      const keys = Object.keys(value);
      for (let i = 0; i < keys.length; i++) {
        if (FORBIDDEN_KEYS.has(keys[i])) {
          throw new HttpsError("invalid-argument", "Dữ liệu yêu cầu chứa khóa không hợp lệ.");
        }
        stack.push({value: value[keys[i]], depth: depth + 1});
      }
    }
  }
}

/**
 * Thay thế cho `onCall` với lớp bảo vệ dùng chung:
 * 1. Kiểm tra payload an toàn.
 * 2. Giới hạn tần suất theo UID + IP (xem rateLimiter.RULES).
 * 3. Che lỗi nội bộ: lỗi không phải HttpsError chỉ trả "internal" chung chung
 *    cho client, chi tiết chỉ ghi log server.
 *
 * Cách dùng: onCallSecure("tenFunction", async (request) => {...})
 *        hoặc onCallSecure("tenFunction", {timeoutSeconds: 60}, async (request) => {...})
 * @param {string} name Tên function (khớp khóa trong RULES)
 * @param {object|Function} optionsOrHandler Options hoặc handler
 * @param {Function} [maybeHandler] Handler khi có options
 * @return {Function} Cloud Function Callable
 */
function onCallSecure(name, optionsOrHandler, maybeHandler) {
  const hasOptions = typeof optionsOrHandler !== "function";
  const options = hasOptions ? optionsOrHandler : {};
  const handler = hasOptions ? maybeHandler : optionsOrHandler;

  return onCall(options, async (request) => {
    assertSafePayload(request.data);
    await enforceRateLimit(request, name);

    try {
      return await handler(request);
    } catch (err) {
      if (err instanceof HttpsError) throw err;
      logger.error(`[${name}] Lỗi không mong đợi: ${err && err.stack ? err.stack : err}`);
      throw new HttpsError("internal", "Lỗi hệ thống. Vui lòng thử lại sau.");
    }
  });
}

module.exports = {onCallSecure, assertSafePayload};
