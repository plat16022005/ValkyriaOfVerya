const {onRequest} = require("firebase-functions/v2/https");
const {checkHttpRateLimit} = require("../shared/rateLimiter");

/**
 * [System Controller] Xử lý các tác vụ hệ thống và kiểm tra kết nối mạng.
 * Cấu hình bảo mật và tối ưu chi phí:
 * - maxInstances: 5 (Khống chế container, chống bùng nổ chi phí khi bị DDoS)
 * - concurrency: 80 (Tối ưu 1 container xử lý 80 ping đồng thời)
 * - memory: 256MiB (Cấu hình RAM tối thiểu)
 * - timeoutSeconds: 10 (Tránh giữ kết nối treo)
 * - Giới hạn tần suất theo IP (RAM) + chỉ cho phép GET/HEAD/OPTIONS + header bảo mật.
 */

const pingConfig = {
  maxInstances: 5,
  minInstances: 1,
  concurrency: 80,
  memory: "256MiB",
  timeoutSeconds: 10,
  cors: true,
};

const HTTP_LIMIT_PER_MINUTE = 120;

/**
 * Áp dụng header bảo mật, kiểm tra method và rate limit theo IP.
 * @param {object} request Request HTTP
 * @param {object} response Response HTTP
 * @param {string} name Tên endpoint
 * @return {boolean} true nếu request được phép xử lý tiếp
 */
function guardHttp(request, response, name) {
  response.set("X-Content-Type-Options", "nosniff");
  response.set("X-Frame-Options", "DENY");
  response.set("Referrer-Policy", "no-referrer");

  if (request.method !== "GET" && request.method !== "HEAD" &&
      request.method !== "OPTIONS") {
    response.status(405).json({error: "Method Not Allowed"});
    return false;
  }

  const limit = checkHttpRateLimit(request, name, HTTP_LIMIT_PER_MINUTE, 60);
  if (!limit.allowed) {
    response.set("Retry-After", String(limit.retryAfterSec));
    response.status(429).json({error: "Too Many Requests"});
    return false;
  }
  return true;
}

// 1. Endpoint HTTP onRequest siêu nhẹ đo RTT (Round Trip Time / Ping)
exports.ping = onRequest(pingConfig, (request, response) => {
  if (!guardHttp(request, response, "ping")) return;

  // Cho phép CDN cache ngắn 1-2 giây để chặn bot spam tại tầng Edge
  response.set("Cache-Control", "public, max-age=1, s-maxage=2");

  response.status(200).json({
    status: "ok",
    serverTimestamp: Date.now(),
  });
});

// 2. Endpoint lấy thời gian chuẩn từ Server (Đồng bộ đồng hồ Client - Server)
exports.getServerTime = onRequest(pingConfig, (request, response) => {
  if (!guardHttp(request, response, "getServerTime")) return;

  response.set("Cache-Control", "no-store, no-cache, must-revalidate, private");

  response.status(200).json({
    serverTimestamp: Date.now(),
  });
});
