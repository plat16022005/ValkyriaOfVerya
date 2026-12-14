using NUnit.Framework;

namespace Valkyria.Tests.EditMode
{
    public class PasswordPolicyTests
    {
        [Test]
        public void Validate_RejectsEmptyOrShortPassword()
        {
            Assert.IsFalse(PasswordPolicy.Validate("", out string errEmpty));
            Assert.IsNotEmpty(errEmpty);

            Assert.IsFalse(PasswordPolicy.Validate("abc1234", out string errShort));
            Assert.IsNotEmpty(errShort);
        }

        [Test]
        public void Validate_RequiresBothLetterAndDigit()
        {
            Assert.IsFalse(PasswordPolicy.Validate("abcdefgh", out _));
            Assert.IsFalse(PasswordPolicy.Validate("12345678", out _));
        }

        [Test]
        public void Validate_RejectsCommonPasswords()
        {
            Assert.IsFalse(PasswordPolicy.Validate("password1", out _));
            Assert.IsFalse(PasswordPolicy.Validate("matkhau123", out _));
            Assert.IsFalse(PasswordPolicy.Validate("qwerty123", out _));
        }

        [Test]
        public void Validate_RejectsOverMaxLength()
        {
            string tooLong = new string('a', PasswordPolicy.MaxLength) + "1";
            Assert.IsFalse(PasswordPolicy.Validate(tooLong, out _));
        }

        [Test]
        public void Validate_AcceptsStrongPassword()
        {
            Assert.IsTrue(PasswordPolicy.Validate("Valkyria2026!", out string err));
            Assert.IsEmpty(err);
        }
    }
}
