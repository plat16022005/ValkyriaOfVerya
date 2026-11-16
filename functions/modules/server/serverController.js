const {onCall, HttpsError} = require("firebase-functions/v2/https");
const logger = require("firebase-functions/logger");
const admin = require("firebase-admin");
const {v1} = require("@google-cloud/firestore");
const {GoogleAuth} = require("google-auth-library");
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const {getValidServerIds} = require("../shared/serverGuard");

/**
 * Nội dung quy tắc bảo mật mặc định cho database gameplay (server-x).
 * Tự động dự phòng nếu không tìm thấy file firestore.server.rules vật lý.
 */
const DEFAULT_SERVER_RULES = `rules_version = '2';

service cloud.firestore {
  match /databases/{database}/documents {

    function isAuthenticated() {
      return request.auth != null;
    }

    function isOwner(userId) {
      return isAuthenticated() && request.auth.uid == userId;
    }

    function isAdminOrManager() {
      return isAuthenticated() && (
        request.auth.token.role in ['admin', 'manager', 'Admin', 'Manager']
      );
    }

    match /Users/{userId} {
      allow read: if isOwner(userId) || isAdminOrManager();
      allow write: if false;
    }

    match /Users/{userId}/UserData/Profile {
      allow read: if isAuthenticated();
      allow write: if false;
    }

    match /Users/{userId}/UserData/{docId} {
      allow read: if isOwner(userId) || isAdminOrManager();
      allow write: if false;
    }

    match /Users/{userId}/GachaHistory/{logId} {
      allow read: if isOwner(userId) || isAdminOrManager();
      allow write: if false;
    }

    match /Leaderboards/{boardId} {
      allow read: if isAuthenticated();
      allow write: if false;

      match /Rankings/{rankId} {
        allow read: if isAuthenticated();
        allow write: if false;
      }
    }

    match /Guilds/{guildId} {
      allow read: if isAuthenticated();
      allow write: if false;

      match /{subCollection=**} {
        allow read: if isAuthenticated();
        allow write: if false;
      }
    }

    match /Mailbox/{mailId} {
      allow read: if isAuthenticated() && (
        resource.data.Type == 'global' ||
        resource.data.ReceiverId == request.auth.uid ||
        resource.data.UserId == request.auth.uid ||
        isAdminOrManager()
      );
      allow write: if false;
    }
    match /ServerConfig/Config {
      allow read: if isAuthenticated();
      allow write: if isAdminOrManager();
    }
      
    match /{document=**} {
      allow write: if false;
    }

  }
}
`;

/**
 * Đọc nội dung file firestore.server.rules từ thư mục dự án
 * @return {string} Nội dung ruleset
 */
function getServerRulesContent() {
  const possiblePaths = [
    path.resolve(__dirname, "../../../firestore.server.rules"),
    path.resolve(__dirname, "../../firestore.server.rules"),
    path.resolve(__dirname, "./firestore.server.rules"),
  ];

  for (const filePath of possiblePaths) {
    if (fs.existsSync(filePath)) {
      try {
        return fs.readFileSync(filePath, "utf8");
      } catch (err) {
        logger.warn(`[Rules] Read ${filePath} failed: ${err.message}`);
      }
    }
  }

  return DEFAULT_SERVER_RULES;
}

/**
 * Lấy Google Project ID hiện tại
 * @return {string} Project ID
 */
function getProjectId() {
  return (
    process.env.GCLOUD_PROJECT ||
    process.env.FIREBASE_CONFIG &&
    JSON.parse(process.env.FIREBASE_CONFIG).projectId ||
    (admin.apps.length && admin.app().options.projectId) ||
    "valkyria-of-verya"
  );
}

/**
 * Phát hành Firebase Rules cho một database cụ thể thông qua Rules API
 * @param {string} projectId ID dự án Firebase
 * @param {string} databaseId ID database shard (VD: server-2)
 * @param {string} rulesContent Nội dung chuỗi rules
 */
async function deployRulesForDatabase(projectId, databaseId, rulesContent) {
  const auth = new GoogleAuth({
    scopes: [
      "https://www.googleapis.com/auth/cloud-platform",
      "https://www.googleapis.com/auth/firebase",
    ],
  });
  const client = await auth.getClient();

  // 1. Tạo Ruleset mới từ nội dung rules
  const rulesetUrl = `https://firebaserules.googleapis.com/v1/projects/${projectId}/rulesets`;
  const rulesetRes = await client.request({
    url: rulesetUrl,
    method: "POST",
    data: {
      source: {
        files: [
          {
            name: "firestore.rules",
            content: rulesContent,
          },
        ],
      },
    },
  });

  const rulesetName = rulesetRes.data.name;
  logger.info(
      `[deployRules] Created Ruleset: ${rulesetName} for ${databaseId}`,
  );

  // 2. Tạo hoặc Cập nhật Release gán Ruleset riêng cho database này
  const releaseName =
    `projects/${projectId}/releases/cloud.firestore/${databaseId}`;

  try {
    await client.request({
      url: `https://firebaserules.googleapis.com/v1/projects/${projectId}/releases`,
      method: "POST",
      data: {
        name: releaseName,
        rulesetName: rulesetName,
      },
    });
    logger.info(`[deployRules] Created new release: ${releaseName}`);
  } catch (createErr) {
    // Nếu Release đã tồn tại thì cập nhật bằng PATCH
    await client.request({
      url: `https://firebaserules.googleapis.com/v1/${releaseName}`,
      method: "PATCH",
      data: {
        release: {
          name: releaseName,
          rulesetName: rulesetName,
        },
      },
    });
    logger.info(`[deployRules] Updated existing release: ${releaseName}`);
  }
}

/**
 * Chìa khóa bí mật nội bộ dùng cho Backend NestJS hoặc dịch vụ nội bộ
 */
const INTERNAL_ADMIN_SECRET = process.env.INTERNAL_ADMIN_SECRET || "";

/**
 * Kiểm tra xem caller có quyền Admin hay không (qua Firebase Auth Token
 * HOẶC chìa khóa bí mật x-internal-secret gửi từ Backend NestJS)
 * @param {object} request Yêu cầu gửi đến Callable Function
 * @return {boolean} true nếu hợp lệ
 */
function verifyAdminAccess(request) {
  const auth = request.auth;
  const role = auth && auth.token && auth.token.role;
  const isAuthAdmin = role === "admin" || role === "Admin";

  const rawRequest = request.rawRequest;
  const headers = rawRequest && rawRequest.headers;
  const secretHeader = headers && headers["x-internal-secret"];

  // Chỉ nhận secret qua header, so sánh hằng-thời-gian; KHÔNG có giá trị
  // mặc định trong mã nguồn (chưa cấu hình env => tắt đường secret).
  let isSecretValid = false;
  if (INTERNAL_ADMIN_SECRET && typeof secretHeader === "string") {
    const a = Buffer.from(secretHeader);
    const b = Buffer.from(INTERNAL_ADMIN_SECRET);
    isSecretValid = a.length === b.length && crypto.timingSafeEqual(a, b);
  }

  return isAuthAdmin || isSecretValid;
}

/**
 * 1. Hàm tạo Server Gameplay mới tự động và áp dụng Rules (Callable onCall)
 * Quy trình 3 bước chuẩn theo Tài liệu Kiến Trúc:
 * - Bước 1: Khởi tạo Database vật lý FirestoreNative qua FirestoreAdminClient
 * - Bước 2: Kích hoạt & Release firestore.server.rules cho database mới
 * - Bước 3: Đăng ký Server mới vào GameConfig/ServerList trên (default) DB
 */
exports.createNewServer = onCall({
  timeoutSeconds: 300,
  memory: "512MiB",
}, async (request) => {
  // 1. Kiểm tra quyền Admin (Token Admin hoặc Secret Key nội bộ từ NestJS)
  if (!verifyAdminAccess(request)) {
    throw new HttpsError(
        "permission-denied",
        "Chỉ Quản trị viên hoặc Dịch vụ Nội bộ mới có quyền tạo máy chủ mới.",
    );
  }

  // 2. Validate tham số đầu vào
  const data = request.data || {};
  const serverId = (data.serverId || "").trim().toLowerCase();
  const serverName = (data.serverName || "").trim();
  const locationId = (
    data.locationId ||
    data.databaseLocation ||
    data.location ||
    data.region ||
    "asia-southeast1"
  ).trim();
  const status = (data.status || "Normal").trim();

  if (!serverId) {
    throw new HttpsError("invalid-argument", "Thiếu serverId (vd: server-2).");
  }

  // Chuẩn hóa format serverId: chỉ gồm chữ thường, số, dấu gạch ngang
  if (!/^[a-z0-9-]+$/.test(serverId)) {
    throw new HttpsError(
        "invalid-argument",
        "serverId chỉ được chứa ký tự thường, số và dấu gạch ngang (-).",
    );
  }

  if (serverId === "(default)" || serverId === "default") {
    throw new HttpsError(
        "invalid-argument",
        "Không thể sử dụng tên database hệ thống mặc định.",
    );
  }

  const finalServerName = serverName || `S - ${serverId}`;
  const projectId = getProjectId();

  logger.info(
      `[createNewServer] Bắt đầu tạo server: ${serverId} ` +
    `(${finalServerName}) - Database location: ${locationId} ` +
    `(Project: ${projectId})`,
  );

  const adminClient = new v1.FirestoreAdminClient({projectId});
  let dbCreated = false;

  // ── Bước 1: Tạo Database Vật Lý trên Google Cloud ──
  try {
    const parent = `projects/${projectId}`;
    logger.info(`[createNewServer] Calling createDatabase: ${serverId}...`);

    const [operation] = await adminClient.createDatabase({
      parent,
      databaseId: serverId,
      database: {
        locationId,
        type: "FIRESTORE_NATIVE",
      },
    });

    // Chờ Google Cloud hoàn tất cấp phát database
    await operation.promise();
    dbCreated = true;
    logger.info(
        `[createNewServer] Tạo database vật lý ${serverId} thành công!`,
    );
  } catch (dbErr) {
    const msg = dbErr.message || "";
    // Nếu database đã tồn tại từ trước (ALREADY_EXISTS / code 6), vẫn tiếp tục
    if (msg.includes("ALREADY_EXISTS") || dbErr.code === 6) {
      logger.warn(
          `[createNewServer] Database ${serverId} đã tồn tại từ trước.`,
      );
      dbCreated = true;
    } else {
      logger.error(`[createNewServer] Lỗi tạo database: ${msg}`);
      throw new HttpsError(
          "internal",
          `Không thể tạo database vật lý trên Google Cloud: ${msg}`,
      );
    }
  }

  // ── Bước 2: Kích hoạt & Release Security Rules cho database mới ──
  let rulesDeployed = false;
  let rulesError = null;
  const rulesContent = getServerRulesContent();

  try {
    logger.info(`[createNewServer] Đang nạp Rules cho database ${serverId}...`);
    await deployRulesForDatabase(projectId, serverId, rulesContent);
    rulesDeployed = true;
    logger.info(`[createNewServer] Áp rules cho ${serverId} thành công!`);
  } catch (rErr) {
    rulesError = rErr.message;
    logger.warn(`[createNewServer] Lỗi gán Rules tự động: ${rulesError}`);
  }

  // ── Bước 3: Đăng ký Server vào GameConfig/ServerList trên (default) DB ──
  const defaultDb = admin.firestore();
  const now = new Date().toISOString();

  const serverInfo = {
    Name: finalServerName,
    DatabaseLocation: locationId,
    Location: locationId,
    Region: locationId,
    Status: status,
    IsNew: true,
    CreatedAt: now,
  };

  await defaultDb.collection("GameConfig").doc("ServerList").set({
    [serverId]: serverInfo,
  }, {merge: true});

  logger.info(
      `[createNewServer] Đã cập nhật GameConfig/ServerList cho ${serverId}!`,
  );

  return {
    success: true,
    serverId,
    serverName: finalServerName,
    databaseLocation: locationId,
    locationId,
    status,
    databaseCreated: dbCreated,
    rulesApplied: rulesDeployed,
    rulesWarning: rulesError ?
      `Đã tạo DB nhưng cần verify Rules: ${rulesError}` : null,
    createdAt: now,
  };
});

/**
 * 2. Hàm cập nhật lại Rules cho một server đã tồn tại (Callable onCall)
 * Tiện ích cho phép Admin cập nhật lại quy tắc mới nhất cho server
 */
exports.applyRulesToServer = onCall(async (request) => {
  if (!verifyAdminAccess(request)) {
    throw new HttpsError(
        "permission-denied",
        "Chỉ Admin hoặc Dịch vụ Nội bộ mới có quyền cập nhật Rules máy chủ.",
    );
  }

  const serverId = ((request.data && request.data.serverId) || "").trim();
  if (!serverId) {
    throw new HttpsError("invalid-argument", "Thiếu serverId.");
  }
  if (!/^[a-z0-9-]+$/.test(serverId)) {
    throw new HttpsError("invalid-argument", "serverId không hợp lệ.");
  }
  // Chỉ áp rules cho server đã đăng ký trong GameConfig/ServerList
  // (chặn "(default)" hoặc tên database lạ).
  const registered = await getValidServerIds();
  if (!registered.has(serverId)) {
    throw new HttpsError(
        "not-found",
        `Máy chủ ${serverId} chưa được đăng ký trong ServerList.`,
    );
  }

  const projectId = getProjectId();
  const rulesContent = getServerRulesContent();

  await deployRulesForDatabase(projectId, serverId, rulesContent);

  return {
    success: true,
    message: `Đã áp dụng rules mới nhất cho máy chủ ${serverId} thành công.`,
    serverId,
  };
});
