const {HttpsError} = require("firebase-functions/v2/https");
const {onCallSecure} = require("../shared/secureCall");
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
      return isAuthenticated()
        && 'role' in request.auth.token
        && request.auth.token.role in ['admin', 'manager', 'Admin', 'Manager'];
    }

    function areImmutableFieldsUnchanged(fields) {
      return !request.resource.data.diff(resource.data).affectedKeys().hasAny(fields);
    }

    match /Users/{userId} {
      allow read: if isOwner(userId) || isAdminOrManager();
      allow write: if false;
    }

    match /{path=**}/UserData/{docId} {
      allow read: if isAdminOrManager();
    }

    match /Users/{userId}/UserData/Profile {
      allow read: if isAuthenticated();
      allow update: if isAdminOrManager();
      allow create, delete: if false;
    }

    match /Users/{userId}/UserData/{docId} {
      allow read: if isOwner(userId) || isAdminOrManager();
      allow update: if isAdminOrManager() && docId in ['Inventory', 'Equipments', 'Heroes', 'Profile'];
      allow create, delete: if false;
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

    function isValidSystemMailRewardItem(item) {
      return item is map
        && item.keys().hasAll(['ItemId', 'Quantity'])
        && item.keys().hasOnly(['ItemId', 'ItemName', 'Quantity', 'Rarity'])
        && item.ItemId is string && item.ItemId.size() >= 1 && item.ItemId.size() <= 80
        && item.Quantity is int && item.Quantity >= 1 && item.Quantity <= 999999
        && (!('ItemName' in item) || (item.ItemName is string && item.ItemName.size() <= 120))
        && (!('Rarity' in item) || (item.Rarity is int && item.Rarity >= 0 && item.Rarity <= 4));
    }

    function isValidSystemMailRewards(rewards) {
      return rewards is map
        && rewards.keys().hasAll(['Gold', 'Gems', 'Energy', 'Items'])
        && rewards.keys().hasOnly(['Gold', 'Gems', 'Energy', 'Items'])
        && rewards.Gold is int && rewards.Gold >= 0 && rewards.Gold <= 1000000000
        && rewards.Gems is int && rewards.Gems >= 0 && rewards.Gems <= 10000000
        && rewards.Energy is int && rewards.Energy >= 0 && rewards.Energy <= 100000
        && rewards.Items is list && rewards.Items.size() <= 30
        && (rewards.Items.size() == 0
            || (isValidSystemMailRewardItem(rewards.Items[0])
                && isValidSystemMailRewardItem(rewards.Items[rewards.Items.size() - 1])));
    }

    function hasValidSystemMailCommonFields(data, mailId, dbId) {
      return mailId.size() >= 6 && mailId.size() <= 64
        && mailId.matches('^[A-Za-z0-9_-]{6,64}$')
        && data.MailId is string && data.MailId == mailId
        && data.ServerId is string && data.ServerId.size() >= 1 && data.ServerId.size() <= 64 && data.ServerId == dbId
        && data.Category is string && data.Category in ['NOTICE', 'COMPENSATION', 'REWARD', 'SUPPORT', 'EVENT']
        && data.Title is string && data.Title.size() >= 1 && data.Title.size() <= 150
        && data.Content is string && data.Content.size() >= 1 && data.Content.size() <= 4000
        && data.SenderName is string && data.SenderName.size() >= 1 && data.SenderName.size() <= 80
        && data.TargetServers is list && data.TargetServers.size() == 1
        && data.TargetServers[0] is string && data.TargetServers[0] == dbId
        && data.ReceiverName is string && data.ReceiverName.size() <= 120
        && data.ReceiverPlayerCode is string && data.ReceiverPlayerCode.size() <= 32
        && data.HasRewards is bool
        && isValidSystemMailRewards(data.Rewards)
        && data.HasRewards == (data.Rewards.Gold > 0 || data.Rewards.Gems > 0 || data.Rewards.Energy > 0 || data.Rewards.Items.size() > 0)
        && data.ReferenceTicketId is string && data.ReferenceTicketId.size() <= 64
        && data.Status is string && data.Status in ['SENT', 'REVOKED']
        && data.ExpiresAt is string && data.ExpiresAt.size() <= 64
        && data.CreatedAt is string && data.CreatedAt.size() >= 1 && data.CreatedAt.size() <= 64
        && data.UpdatedAt is string && data.UpdatedAt.size() >= 1 && data.UpdatedAt.size() <= 64
        && data.CreatedBy is string && data.CreatedBy.size() >= 1 && data.CreatedBy.size() <= 200
        && data.UpdatedBy is string && data.UpdatedBy.size() >= 1 && data.UpdatedBy.size() <= 200;
    }

    function isValidGlobalMail(data, mailId, dbId) {
      return data.keys().hasAll([
          'MailId', 'ServerId', 'Type', 'Category', 'Title', 'Content', 'SenderName',
          'TargetServers', 'ReceiverId', 'UserId', 'ReceiverName', 'ReceiverPlayerCode',
          'HasRewards', 'Rewards', 'ReferenceTicketId', 'Status', 'ExpiresAt',
          'CreatedAt', 'UpdatedAt', 'CreatedBy', 'UpdatedBy'
        ])
        && data.keys().hasOnly([
          'MailId', 'ServerId', 'Type', 'Category', 'Title', 'Content', 'SenderName',
          'TargetServers', 'ReceiverId', 'UserId', 'ReceiverName', 'ReceiverPlayerCode',
          'HasRewards', 'Rewards', 'ReferenceTicketId', 'Status', 'ExpiresAt',
          'CreatedAt', 'UpdatedAt', 'CreatedBy', 'UpdatedBy'
        ])
        && hasValidSystemMailCommonFields(data, mailId, dbId)
        && data.Type is string && data.Type == 'global'
        && data.ReceiverId is string && data.ReceiverId == ''
        && data.UserId is string && data.UserId == '';
    }

    function isValidPersonalMail(data, mailId, userId, dbId) {
      return data.keys().hasAll([
          'MailId', 'ServerId', 'Type', 'Category', 'Title', 'Content', 'SenderName',
          'TargetServers', 'ReceiverId', 'UserId', 'ReceiverName', 'ReceiverPlayerCode',
          'HasRewards', 'Rewards', 'ReferenceTicketId', 'Status',
          'IsRead', 'IsClaimed', 'ClaimedAt', 'ExpiresAt',
          'CreatedAt', 'UpdatedAt', 'CreatedBy', 'UpdatedBy'
        ])
        && data.keys().hasOnly([
          'MailId', 'ServerId', 'Type', 'Category', 'Title', 'Content', 'SenderName',
          'TargetServers', 'ReceiverId', 'UserId', 'ReceiverName', 'ReceiverPlayerCode',
          'HasRewards', 'Rewards', 'ReferenceTicketId', 'Status',
          'IsRead', 'IsClaimed', 'ClaimedAt', 'ExpiresAt',
          'CreatedAt', 'UpdatedAt', 'CreatedBy', 'UpdatedBy'
        ])
        && hasValidSystemMailCommonFields(data, mailId, dbId)
        && data.Type is string && data.Type == 'personal'
        && data.ReceiverId is string && data.ReceiverId.size() >= 1 && data.ReceiverId.size() <= 128 && data.ReceiverId == userId
        && data.UserId is string && data.UserId == userId
        && data.IsRead is bool
        && data.IsClaimed is bool
        && data.ClaimedAt is string && data.ClaimedAt.size() <= 64;
    }

    match /{path=**}/Mailbox/{mailId} {
      allow read: if isAdminOrManager();
    }

    match /Mailbox/{mailId} {
      allow read: if isAdminOrManager()
        || (
          isAuthenticated()
          && resource.data.Status == 'SENT'
          && resource.data.Type == 'global'
        );
      allow create: if isAdminOrManager()
        && isValidGlobalMail(request.resource.data, mailId, database)
        && request.resource.data.Status == 'SENT';
      allow update: if isAdminOrManager()
        && isValidGlobalMail(request.resource.data, mailId, database)
        && areImmutableFieldsUnchanged([
          'MailId', 'ServerId', 'Type', 'TargetServers',
          'ReceiverId', 'UserId', 'CreatedAt', 'CreatedBy'
        ]);
      allow delete: if isAdminOrManager();
    }

    match /Users/{userId}/Mailbox/{mailId} {
      allow read: if isAdminOrManager()
        || (
          isOwner(userId)
          && resource.data.Status == 'SENT'
        );
      allow create: if (
          isAdminOrManager()
          || (
            isOwner(userId)
            && request.resource.data.Category == 'EVENT'
            && request.resource.data.ReferenceTicketId.size() >= 1
          )
        )
        && isValidPersonalMail(request.resource.data, mailId, userId, database)
        && request.resource.data.Status == 'SENT'
        && request.resource.data.IsRead == false
        && request.resource.data.IsClaimed == false
        && request.resource.data.ClaimedAt == '';
      allow update: if isAdminOrManager()
        && isValidPersonalMail(request.resource.data, mailId, userId, database)
        && areImmutableFieldsUnchanged([
          'MailId', 'ServerId', 'Type', 'TargetServers',
          'ReceiverId', 'UserId', 'IsRead', 'IsClaimed', 'ClaimedAt',
          'CreatedAt', 'CreatedBy'
        ]);
      allow delete: if isAdminOrManager();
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
 * Đọc nội dung file firestore.server.rules từ request hoặc từ thư mục dự án
 * @param {string=} customRulesContent Nội dung rules truyền từ Backend quản trị
 * @return {string} Nội dung ruleset
 */
function getServerRulesContent(customRulesContent) {
  if (
    typeof customRulesContent === "string" &&
    customRulesContent.includes("service cloud.firestore")
  ) {
    return customRulesContent;
  }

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
exports.createNewServer = onCallSecure("createNewServer", {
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
  const rulesContent = getServerRulesContent(data.rulesContent);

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
exports.applyRulesToServer = onCallSecure("applyRulesToServer", async (request) => {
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
  const rulesContent = getServerRulesContent(
      request.data && request.data.rulesContent,
  );

  await deployRulesForDatabase(projectId, serverId, rulesContent);

  return {
    success: true,
    message: `Đã áp dụng rules mới nhất cho máy chủ ${serverId} thành công.`,
    serverId,
  };
});
