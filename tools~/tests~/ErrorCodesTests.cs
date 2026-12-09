using NUnit.Framework;
using Codes = Ezoic.Ads.EzoicErrorCodes;

namespace Ezoic.Unity.Tests
{
    public class ErrorCodesTests
    {
        [Test]
        public void LoadInProgress_IsCode3007()
        {
            Assert.That(Codes.LoadInProgress, Is.EqualTo(3007));
        }

        [Test]
        public void LoadInProgress_IsNotReportedAsALoadFailure()
        {
            Assert.That(Codes.IsReportedLoadFailure(3007), Is.False);
        }

        [TestCase(3001)] // NoFill
        [TestCase(3003)] // AdLoadFailed
        [TestCase(1001)] // NotInitialized
        [TestCase(-1)]   // code could not be read
        public void OtherCodes_AreReported(int code)
        {
            Assert.That(Codes.IsReportedLoadFailure(code), Is.True);
        }
    }
}
