const {HttpsError} = require("firebase-functions/v2/https");
const {onSchedule} = require("firebase-functions/v2/scheduler");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {onCallSecure} = require("../shared/secureCall");
const {
  hashKey,
  getClientIp,
  consumePersistent,
  purgeExpiredDocs,
} = require("../shared/rateLimiter");

/**
 * [Login Guard] Chống dò mật khẩu / credential stuffing / spam tạo tài khoản.
 *
 * Unity gọi theo thứ tự: checkLoginAllowed -> Firebase Auth -> reportLoginFailure
 * (khi sai mật khẩu) hoặc reportLoginSuccess (khi đúng).
 * Có 3 lớp khóa độc lập (Firestore `LoginThrottle` trên Master DB):
 * - pair  : (email + IP) -> chặn dò mật khẩu 1 tài khoản từ 1 máy
 * - email : (email, mọi IP) -> chặn tấn công phân tán nhắm 1 tài khoản
 * - ip    : (IP, mọi email) -> chặn password spraying / credential stuffing
 * Thời gian khóa tăng dần khi tái phạm (exponential backoff).
 */

const COLLECTION = "LoginThrottle";
const DAY_MS = 24 * 60 * 60 * 1000;
const POLICIES = {
  pair: {maxFailures: 5, windowSec: 900, lockSteps: [60, 300, 900, 1800, 3600]},
  email: {maxFailures: 20, windowSec: 3600, lockSteps: [900, 1800, 3600]},
  ip: {maxFailures: 15, windowSec: 900, lockSteps: [900, 1800, 3600]},
};
const ACTIONS = ["login", "register", "reset", "guest"];
const EMAIL_RE = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

/**
 * Chuẩn hóa email: chữ thường, cắt khoảng trắng, giới hạn độ dài.
 * @param {*} raw Giá trị thô
 * @return {string} Email chuẩn hóa hoặc chuỗi rỗng nếu không hợp lệ
 */
function normalizeEmail(raw) {
  const email = String(raw || "").trim().toLowerCase().slice(0, 254);
  return EMAIL_RE.test(email) ? email : "";
}

/**
 * Tạo ba tham chiếu document khóa cho (email, ip).
 * @param {string} email Email chuẩn hóa
 * @param {string} ip Địa chỉ IP
 * @return {{pair: object, email: object, ip: object}} Các DocumentReference
 */
function buildRefs(email, ip) {
  const col = admin.firestore().collection(COLLECTION);
  return {
    pair: col.doc(`pair_${hashKey(`${email}|${ip}`)}`),
    email: col.doc(`email_${hashKey(email)}`),
    ip: col.doc(`ip_${hashKey(ip)}`),
  };
}

/**
 * Tính trạng thái mới của 1 bộ đếm sau một lần đăng nhập thất bại.
 * @param {object|undefined} prevData Dữ liệu cũ của document
 * @param {object} policy Chính sách khóa
 * @param {number} nowMs Thời điểm hiện tại
 * @return {{data: object, lockedUntilMs: number, failures: number}} Trạng thái mới
 */
function computeFailureState(prevData, policy, nowMs) {
  const d = prevData || {};
  let failures = Number(d.Failures) || 0;
  let windowStartMs = Number(d.WindowStartMs) || 0;
  let lockCount = Number(d.LockCount) || 0;
  let lockedUntilMs = Number(d.LockedUntilMs) || 0;
  const lastFailureMs = Number(d.LastFailureMs) || 0;

  if (!windowStartMs || nowMs - windowStartMs > policy.windowSec * 1000) {
    failures = 0;
    windowStartMs = nowMs;
  }
  if (lastFailureMs && nowMs - lastFailureMs > DAY_MS) {
    lockCount = 0;
  }

  if (lockedUntilMs <= nowMs) {
    failures += 1;
    if (failures >= policy.maxFailures) {
      const step = policy.lockSteps[Math.min(lockCount, policy.lockSteps.length - 1)];
      lockedUntilMs = nowMs + step * 1000;
      lockCount += 1;
      failures = 0;
      windowStartMs = nowMs;
    }
  }

  return {
    data: {
      Failures: failures,
      WindowStartMs: windowStartMs,
      LockCount: lockCount,
      LockedUntilMs: lockedUntilMs,
      LastFailureMs: nowMs,
      ExpiresAt: new Date(Math.max(lockedUntilMs, nowMs) + DAY_MS + 3600 * 1000),
    },
    lockedUntilMs,
    failures,
  };
}

/**
 * Tính số giây còn bị khóa dựa trên các document khóa.
 * @param {Array<object>} snaps Danh sách DocumentSnapshot
 * @param {number} nowMs Thời điểm hiện tại
 * @return {number} Số giây phải chờ (0 nếu không bị khóa)
 */
function remainingLockSeconds(snaps, nowMs) {
  let maxUntil = 0;
  for (let i = 0; i < snaps.length; i++) {
    if (snaps[i] && snaps[i].exists) {
      const until = Number((snaps[i].data() || {}).LockedUntilMs) || 0;
      if (until > maxUntil) maxUntil = until;
    }
  }
  return maxUntil > nowMs ? Math.ceil((maxUntil - nowMs) / 1000) : 0;
}

/**
 * Tạo thông báo tiếng Việt khi bị khóa tạm thời.
 * @param {number} seconds Số giây còn lại
 * @return {string} Thông báo
 */
function buildLockedMessage(seconds) {
  const minutes = Math.ceil(seconds / 60);
  const human = seconds >= 90 ? `${minutes} phút` : `${seconds} giây`;
  return `Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau ${human}.`;
}

/**
 * Kiểm tra trước khi cho phép đăng nhập / đăng ký / quên mật khẩu / đăng nhập khách.
 * Payload: { action: "login"|"register"|"reset"|"guest", email?: string }
 * Không yêu cầu đăng nhập (gọi trước khi xác thực).
 */
exports.checkLoginAllowed = onCallSecure("checkLoginAllowed", async (request) => {
  const data = request.data || {};
  const action = ACTIONS.includes(data.action) ? data.action : "login";
  const email = normalizeEmail(data.email);
  const ip = getClientIp(request);
  const nowMs = Date.now();

  if (action === "login") {
    if (!email) return {success: true, allowed: true, retryAfterSeconds: 0};

    const refs = buildRefs(email, ip);
    const snaps = await Promise.all([
      refs.pair.get(),
      refs.email.get(),
      refs.ip.get(),
    ]);
    const wait = remainingLockSeconds(snaps, nowMs);
    if (wait > 0) {
      return {
        success: true,
        allowed: false,
        retryAfterSeconds: wait,
        message: buildLockedMessage(wait),
      };
    }
    return {success: true, allowed: true, retryAfterSeconds: 0};
  }

  // Các hành động khác: đếm số lần thực hiện theo IP / email trong 1 giờ
  const checks = [];
  if (action === "register") {
    checks.push(consumePersistent(`auth|register|ip|${ip}`, 10, 3600));
  } else if (action === "guest") {
    checks.push(consumePersistent(`auth|guest|ip|${ip}`, 30, 3600));
  } else if (action === "reset") {
    checks.push(consumePersistent(`auth|reset|ip|${ip}`, 10, 3600));
    if (email) {
      checks.push(consumePersistent(`auth|reset|email|${email}`, 3, 3600));
    }
  }

  const results = await Promise.all(checks);
  let wait = 0;
  for (let i = 0; i < results.length; i++) {
    if (!results[i].allowed) wait = Math.max(wait, results[i].retryAfterSec);
  }
  if (wait > 0) {
    return {
      success: true,
      allowed: false,
      retryAfterSeconds: wait,
      message: `Bạn thao tác quá nhanh. Vui lòng thử lại sau ${Math.ceil(wait / 60)} phút.`,
    };
  }
  return {success: true, allowed: true, retryAfterSeconds: 0};
});

/**
 * Ghi nhận một lần đăng nhập thất bại (sai mật khẩu / tài khoản không tồn tại).
 * Payload: { email: string }
 */
exports.reportLoginFailure = onCallSecure("reportLoginFailure", async (request) => {
  const data = request.data || {};
  const email = normalizeEmail(data.email);
  if (!email) {
    return {success: true, locked: false, retryAfterSeconds: 0, remainingAttempts: POLICIES.pair.maxFailures};
  }

  const ip = getClientIp(request);
  const refs = buildRefs(email, ip);
  const nowMs = Date.now();

  const outcome = await admin.firestore().runTransaction(async (tx) => {
    const [pairSnap, emailSnap, ipSnap] = await Promise.all([
      tx.get(refs.pair),
      tx.get(refs.email),
      tx.get(refs.ip),
    ]);

    const pair = computeFailureState(pairSnap.exists ? pairSnap.data() : null, POLICIES.pair, nowMs);
    const emailState = computeFailureState(emailSnap.exists ? emailSnap.data() : null, POLICIES.email, nowMs);
    const ipState = computeFailureState(ipSnap.exists ? ipSnap.data() : null, POLICIES.ip, nowMs);

    tx.set(refs.pair, pair.data);
    tx.set(refs.email, emailState.data);
    tx.set(refs.ip, ipState.data);

    return {pair, emailState, ipState};
  });

  const lockedUntilMs = Math.max(
      outcome.pair.lockedUntilMs,
      outcome.emailState.lockedUntilMs,
      outcome.ipState.lockedUntilMs,
  );
  const wait = lockedUntilMs > nowMs ? Math.ceil((lockedUntilMs - nowMs) / 1000) : 0;

  if (wait > 0) {
    logger.warn(`[loginGuard] Khóa đăng nhập ${wait}s (email-hash=${hashKey(email).slice(0, 8)}).`);
  }

  return {
    success: true,
    locked: wait > 0,
    retryAfterSeconds: wait,
    remainingAttempts: Math.max(0, POLICIES.pair.maxFailures - outcome.pair.failures),
    message: wait > 0 ? buildLockedMessage(wait) : "",
  };
});

/**
 * Đăng nhập thành công (đã xác thực): xóa bộ đếm sai của cặp (email, IP).
 * Email lấy từ Auth token nên không thể giả mạo để xóa khóa của người khác.
 * Không xóa bộ đếm theo IP / theo email tổng để tránh bị lợi dụng.
 */
exports.reportLoginSuccess = onCallSecure("reportLoginSuccess", async (request) => {
  if (!request.auth || !request.auth.uid) {
    throw new HttpsError("unauthenticated", "Yêu cầu đăng nhập.");
  }
  const email = normalizeEmail(request.auth.token && request.auth.token.email);
  if (!email) return {success: true};

  const refs = buildRefs(email, getClientIp(request));
  await refs.pair.delete().catch(() => null);
  return {success: true};
});

/**
 * Dọn dẹp dữ liệu giới hạn tần suất / khóa đăng nhập đã hết hạn (mỗi ngày).
 */
exports.cleanupSecurityData = onSchedule(
    {schedule: "every day 03:30", timeZone: "Asia/Ho_Chi_Minh"},
    async () => {
      try {
        const a = await purgeExpiredDocs("RateLimits", 10);
        const b = await purgeExpiredDocs(COLLECTION, 10);
        logger.info(`[cleanupSecurityData] Đã xóa RateLimits=${a}, LoginThrottle=${b}`);
      } catch (err) {
        logger.error(`[cleanupSecurityData] Lỗi: ${err.message}`);
      }
    },
);
