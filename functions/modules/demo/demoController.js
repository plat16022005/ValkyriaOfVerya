const {onRequest, onCall} = require("firebase-functions/v2/https");
const logger = require("firebase-functions/logger");

// 1. Endpoint HTTP onRequest cơ bản
exports.helloWorld = onRequest((request, response) => {
  logger.info("Hello logs!", {structuredData: true});
  response.send("Hello from Firebase!");
});

// 2. Endpoint HTTP onRequest kiểm thử cho Unity (Cách 2 - REST API)
exports.testGameFunction = onRequest((request, response) => {
  response.set("Access-Control-Allow-Origin", "*");
  response.set("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
  response.set("Access-Control-Allow-Headers", "Content-Type, Authorization");

  if (request.method === "OPTIONS") {
    response.status(204).send("");
    return;
  }

  const data = request.body || {};
  const playerName = data.playerName ||
    request.query.playerName ||
    "Chiến Binh";
  const action = data.action || request.query.action || "ping";
  const authHeader = request.headers.authorization || "";

  logger.info(`[testGameFunction] Player: ${playerName}, Action: ${action}`);

  response.status(200).json({
    success: true,
    message: `Server nhận thành công yêu cầu từ [${playerName}]!`,
    action: action,
    serverTimestamp: Date.now(),
    bonusGold: 500,
    hasAuthToken: Boolean(authHeader),
  });
});

// 3. Endpoint Callable onCall kiểm thử cho Unity (Cách 1 - Chuẩn Firebase)
exports.testCallableGameFunction = onCall((request) => {
  const uid = request.auth ? request.auth.uid : "Khách ẩn danh (Chưa login)";
  const heroName = (request.data && request.data.heroName) ||
    "Valkyrie Chiến Binh";

  logger.info(`[testCallableGameFunction] UID: ${uid}, Hero: ${heroName}`);

  return {
    success: true,
    message: `[Callable onCall] Chào mừng ${heroName} gia nhập trận chiến!`,
    callerUid: uid,
    bonusGems: 100,
    serverTimestamp: Date.now(),
  };
});

