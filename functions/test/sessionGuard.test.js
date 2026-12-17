const test = require("node:test");
const assert = require("node:assert/strict");

const {
  SESSION_ID_REGEX,
  sanitizeSessionId,
  resolveSessionId,
  shouldClaimActiveSession,
} = require("../modules/user/sessionGuardHelper");

test("sanitizeSessionId accepts valid tokens and trims whitespace", () => {
  assert.equal(
      sanitizeSessionId("  abcDEF123456_xyz-99  "),
      "abcDEF123456_xyz-99",
  );
  assert.equal(sanitizeSessionId("123456789012"), "123456789012");
  assert.equal(sanitizeSessionId("a".repeat(64)), "a".repeat(64));
});

test("sanitizeSessionId rejects invalid, empty, or malformed inputs", () => {
  assert.equal(sanitizeSessionId(null), "");
  assert.equal(sanitizeSessionId(undefined), "");
  assert.equal(sanitizeSessionId(123456789012), "");
  assert.equal(sanitizeSessionId(""), "");
  assert.equal(sanitizeSessionId("   "), "");
  assert.equal(sanitizeSessionId("short_123"), "");
  assert.equal(sanitizeSessionId("a".repeat(65)), "");
  assert.equal(sanitizeSessionId("invalid session id"), "");
  assert.equal(sanitizeSessionId("bad$token!1234"), "");
});

test("resolveSessionId keeps valid client token or generates new 32-char hex ID", () => {
  const validClient = "device_session_abc123";
  assert.equal(resolveSessionId(validClient), validClient);

  const generatedA = resolveSessionId("");
  const generatedB = resolveSessionId("bad");
  assert.match(generatedA, SESSION_ID_REGEX);
  assert.match(generatedB, SESSION_ID_REGEX);
  assert.equal(generatedA.length, 32);
  assert.notEqual(generatedA, generatedB);
});

test("shouldClaimActiveSession returns true only for matching non-empty caller and target UID", () => {
  assert.equal(shouldClaimActiveSession("uid_1", "uid_1"), true);
  assert.equal(shouldClaimActiveSession("uid_admin", "uid_player"), false);
  assert.equal(shouldClaimActiveSession("", "uid_1"), false);
  assert.equal(shouldClaimActiveSession("uid_1", ""), false);
  assert.equal(shouldClaimActiveSession(null, null), false);
});
