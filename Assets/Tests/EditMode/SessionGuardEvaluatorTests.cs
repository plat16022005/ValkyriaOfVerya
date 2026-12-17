using NUnit.Framework;

namespace Valkyria.Tests.EditMode
{
    public class SessionGuardEvaluatorTests
    {
        [Test]
        public void IsMaintenanceBypassRole_RecognizesPrivilegedRolesOnly()
        {
            Assert.IsTrue(SessionGuardEvaluator.IsMaintenanceBypassRole("admin"));
            Assert.IsTrue(SessionGuardEvaluator.IsMaintenanceBypassRole(" Admin "));
            Assert.IsTrue(SessionGuardEvaluator.IsMaintenanceBypassRole("manager"));
            Assert.IsTrue(SessionGuardEvaluator.IsMaintenanceBypassRole("tester"));
            Assert.IsTrue(SessionGuardEvaluator.IsMaintenanceBypassRole("whitelist"));
            Assert.IsTrue(SessionGuardEvaluator.IsMaintenanceBypassRole("developer"));

            Assert.IsFalse(SessionGuardEvaluator.IsMaintenanceBypassRole("player"));
            Assert.IsFalse(SessionGuardEvaluator.IsMaintenanceBypassRole(""));
            Assert.IsFalse(SessionGuardEvaluator.IsMaintenanceBypassRole(null));
        }

        [Test]
        public void ShouldKickForGlobalMaintenance_IgnoresCacheAndTriggersOnLiveMaintenance()
        {
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForGlobalMaintenance(isMaintenance: false, isFromCache: false));
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForGlobalMaintenance(isMaintenance: true, isFromCache: true));
            Assert.IsTrue(SessionGuardEvaluator.ShouldKickForGlobalMaintenance(isMaintenance: true, isFromCache: false));
        }

        [Test]
        public void ShouldKickForServerMaintenance_RespectsWhitelistAndBanStatus()
        {
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance: false, allowTesterWhitelist: false, userRole: "player", isBanned: false, isFromCache: false));

            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance: true, allowTesterWhitelist: false, userRole: "player", isBanned: false, isFromCache: true));

            Assert.IsTrue(SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance: true, allowTesterWhitelist: true, userRole: "player", isBanned: false, isFromCache: false));

            Assert.IsTrue(SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance: true, allowTesterWhitelist: false, userRole: "admin", isBanned: false, isFromCache: false));

            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance: true, allowTesterWhitelist: true, userRole: "admin", isBanned: false, isFromCache: false));

            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance: true, allowTesterWhitelist: true, userRole: "tester", isBanned: false, isFromCache: false));

            Assert.IsTrue(SessionGuardEvaluator.ShouldKickForServerMaintenance(
                isMaintenance: true, allowTesterWhitelist: true, userRole: "admin", isBanned: true, isFromCache: false));
        }

        [Test]
        public void ShouldKickForConcurrentLogin_IgnoresCacheEmptyAndMatchingIds()
        {
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForConcurrentLogin("sessA", "sessB", isFromCache: true));
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForConcurrentLogin("", "sessB", isFromCache: false));
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForConcurrentLogin("sessA", null, isFromCache: false));
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForConcurrentLogin("sessA", "  sessA ", isFromCache: false));

            Assert.IsTrue(SessionGuardEvaluator.ShouldKickForConcurrentLogin("sessA", "sessB", isFromCache: false));
        }

        [Test]
        public void ShouldKickForAccountBan_DetectsFlagOrBannedStatusWhenNotCached()
        {
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForAccountBan(true, "banned", isFromCache: true));
            Assert.IsFalse(SessionGuardEvaluator.ShouldKickForAccountBan(false, "active", isFromCache: false));

            Assert.IsTrue(SessionGuardEvaluator.ShouldKickForAccountBan(true, "active", isFromCache: false));
            Assert.IsTrue(SessionGuardEvaluator.ShouldKickForAccountBan(false, " Banned ", isFromCache: false));
        }
    }
}
