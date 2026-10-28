const {onRequest} = require("firebase-functions/v2/https");

/**
 * [System Controller] Xử lý các tác vụ hệ thống và kiểm tra kết nối mạng.
 * Cấu hình bảo mật và tối ưu chi phí:
 * - maxInstances: 2 (Khống chế container, chống bùng nổ chi phí khi bị DDoS)
 * - concurrency: 80 (Tối ưu 1 container xử lý 80 ping đồng thời)
 * - memory: 128MiB (Cấu hình RAM tối thiểu rẻ nhất)
 * - timeoutSeconds: 10 (Tránh giữ kết nối treo)
 */

const pingConfig = {
  maxInstances: 5,
  minInstances: 1,
  concurrency: 80,
  memory: "256MiB",
  timeoutSeconds: 10,
  cors: true,
};

// 1. Endpoint HTTP onRequest siêu nhẹ đo RTT (Round Trip Time / Ping)
exports.ping = onRequest(pingConfig, (request, response) => {
  // Cho phép CDN cache ngắn 1-2 giây để chặn bot spam tại tầng Edge
  response.set("Cache-Control", "public, max-age=1, s-maxage=2");

  response.status(200).json({
    status: "ok",
    serverTimestamp: Date.now(),
  });
});

// 2. Endpoint lấy thời gian chuẩn từ Server (Đồng bộ đồng hồ Client - Server)
exports.getServerTime = onRequest(pingConfig, (request, response) => {
  response.set("Cache-Control", "no-store, no-cache, must-revalidate, private");

  response.status(200).json({
    serverTimestamp: Date.now(),
  });
});
