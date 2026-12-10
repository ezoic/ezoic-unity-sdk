using System.IO;
using Ezoic.Ads.Editor;
using NUnit.Framework;

namespace Ezoic.Unity.Tests
{
    // The text transforms behind the "Include Meta Audience Network" Editor setting, alone and
    // together with "Include Ezoic CMP" (Editor/EzoicCmpProjectTransforms.cs).
    public class GradleMetaExclusionTests
    {
        private const string ExcludeAdapter = "exclude group: 'com.google.ads.mediation', module: 'facebook'";
        private const string ExcludeSdk = "exclude group: 'com.facebook.android', module: 'audience-network-sdk'";
        private const string ExcludeCmp = "exclude group: 'com.ezoic.sdk', module: 'ezoic-cmp-sdk'";

        private const string UnityLibrary =
            "apply plugin: 'com.android.library'\n" +
            "\n" +
            "dependencies {\n" +
            "    implementation fileTree(dir: 'libs', include: ['*.jar'])\n" +
            "// Android Resolver Dependencies Start\n" +
            "    implementation 'com.ezoic.sdk:ezoic-ads-sdk:1.29.0' // Packages/com.ezoic.ads/Editor/EzoicDependencies.xml:21\n" +
            "// Android Resolver Dependencies End\n" +
            "}\n";

        [Test]
        public void Off_ExcludesTheAdapterAndTheMetaSdk_InOneBlock()
        {
            string result = GradleMetaExclusion.Apply(UnityLibrary, includeMeta: false);

            Assert.That(result, Does.StartWith(UnityLibrary));
            Assert.That(result, Does.Contain("configurations.all {\n    " + ExcludeAdapter + "\n    " + ExcludeSdk + "\n}\n"));
            Assert.That(result, Does.EndWith("// END Ezoic Meta Audience Network exclusion\n"));
            Assert.That(result, Does.Not.Contain(ExcludeCmp));
            Assert.That(GradleMetaExclusion.HasExclusion(result), Is.True);
            Assert.That(GradleCmpExclusion.HasExclusion(result), Is.False);
        }

        [Test]
        public void Off_IsIdempotent()
        {
            string once = GradleMetaExclusion.Apply(UnityLibrary, includeMeta: false);

            Assert.That(GradleMetaExclusion.Apply(once, includeMeta: false), Is.EqualTo(once));
        }

        [Test]
        public void On_LeavesAScriptWithoutTheBlockUnchanged()
        {
            Assert.That(GradleMetaExclusion.Apply(UnityLibrary, includeMeta: true), Is.EqualTo(UnityLibrary));
            Assert.That(GradleMetaExclusion.HasExclusion(UnityLibrary), Is.False);
        }

        [Test]
        public void On_AfterOff_RestoresTheOriginal()
        {
            string off = GradleMetaExclusion.Apply(UnityLibrary, includeMeta: false);

            Assert.That(GradleMetaExclusion.Apply(off, includeMeta: true), Is.EqualTo(UnityLibrary));
        }

        [Test]
        public void Off_KotlinDsl_UsesKotlinSyntax()
        {
            string result = GradleMetaExclusion.Apply("dependencies {\n}\n", includeMeta: false, kotlinDsl: true);

            Assert.That(result, Does.Contain(
                "    exclude(group = \"com.google.ads.mediation\", module = \"facebook\")\n" +
                "    exclude(group = \"com.facebook.android\", module = \"audience-network-sdk\")\n"));
            Assert.That(result, Does.Not.Contain(ExcludeAdapter));
        }

        [Test]
        public void Off_KeepsWindowsLineEndings()
        {
            string crlf = UnityLibrary.Replace("\n", "\r\n");

            string result = GradleMetaExclusion.Apply(crlf, includeMeta: false);

            Assert.That(result.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
            Assert.That(GradleMetaExclusion.Apply(result, includeMeta: true), Is.EqualTo(crlf));
        }

        [Test]
        public void CmpOff_DoesNotTouchTheMetaBlock()
        {
            string metaOff = GradleMetaExclusion.Apply(UnityLibrary, includeMeta: false);

            string result = GradleCmpExclusion.Apply(metaOff, includeCmp: true);

            Assert.That(result, Is.EqualTo(metaOff));
        }

        [TestCase(true, true)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(false, false)]
        public void Both_GiveTheBlocksForTheSettings(bool includeCmp, bool includeMeta)
        {
            string result = GradleEzoicExclusions.Apply(UnityLibrary, includeCmp, includeMeta);

            Assert.That(result, Does.StartWith(UnityLibrary));
            Assert.That(GradleCmpExclusion.HasExclusion(result), Is.EqualTo(!includeCmp));
            Assert.That(GradleMetaExclusion.HasExclusion(result), Is.EqualTo(!includeMeta));
            Assert.That(result.Contains(ExcludeCmp), Is.EqualTo(!includeCmp));
            Assert.That(result.Contains(ExcludeAdapter), Is.EqualTo(!includeMeta));
            Assert.That(result.Contains(ExcludeSdk), Is.EqualTo(!includeMeta));
            if (includeCmp && includeMeta)
            {
                Assert.That(result, Is.EqualTo(UnityLibrary));
            }
        }

        [Test]
        public void Both_AnySettingsAfterAnyOthers_GiveTheSameTextAsFromTheOriginal()
        {
            bool[] values = { true, false };
            foreach (bool cmpBefore in values)
            foreach (bool metaBefore in values)
            foreach (bool cmpAfter in values)
            foreach (bool metaAfter in values)
            {
                string before = GradleEzoicExclusions.Apply(UnityLibrary, cmpBefore, metaBefore);

                string result = GradleEzoicExclusions.Apply(before, cmpAfter, metaAfter);

                Assert.That(result, Is.EqualTo(GradleEzoicExclusions.Apply(UnityLibrary, cmpAfter, metaAfter)),
                    "CMP " + cmpBefore + " -> " + cmpAfter + ", Meta " + metaBefore + " -> " + metaAfter);
            }
        }

        [Test]
        public void Both_Off_PutsTheCmpBlockBeforeTheMetaBlock()
        {
            string result = GradleEzoicExclusions.Apply(UnityLibrary, includeCmp: false, includeMeta: false);

            Assert.That(result.IndexOf(GradleCmpExclusion.EndMarker, System.StringComparison.Ordinal),
                Is.LessThan(result.IndexOf(GradleMetaExclusion.BeginMarker, System.StringComparison.Ordinal)));
            Assert.That(result, Does.EndWith(GradleMetaExclusion.EndMarker + "\n"));
        }
    }

    public class XcodeAdsProductMetaTests
    {
        private const string DistDependency = "7E8F9A0B1C2D3E4F5A6B7C8D";
        private const string DistBuildFile = "5A1C2E3F4B5D6E7F8A9B0C1D";
        private const string DistPackage = "package = 0F1A2B3C4D5E6F7A8B9C0D1E /* XCRemoteSwiftPackageReference \"ezoic-swift-sdk-dist\" */;\n\t\t\tproductName = ";

        private static readonly string[] AdsProducts =
        {
            "EzoicAdsSDK", "EzoicAdsSDKWithoutCMP", "EzoicAdsSDKNoMeta", "EzoicAdsSDKWithoutCMPNoMeta",
        };

        private static string Fixture()
        {
            return File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "unity-edm-spm.pbxproj"));
        }

        // The fixture's ezoic-swift-sdk-dist product dependency (and its comments) switched from
        // one product to another, as the edit must leave it. The same-named product of another
        // package in the fixture stays.
        private static string WithDistProduct(string text, string from, string to)
        {
            return text
                .Replace(DistDependency + " /* " + from + " */", DistDependency + " /* " + to + " */")
                .Replace(DistPackage + from + ";", DistPackage + to + ";")
                .Replace(DistBuildFile + " /* " + from + " in Frameworks */", DistBuildFile + " /* " + to + " in Frameworks */");
        }

        [TestCase(true, true, "EzoicAdsSDK")]
        [TestCase(false, true, "EzoicAdsSDKWithoutCMP")]
        [TestCase(true, false, "EzoicAdsSDKNoMeta")]
        [TestCase(false, false, "EzoicAdsSDKWithoutCMPNoMeta")]
        public void ProductFor_TheSettings(bool includeCmp, bool includeMeta, string product)
        {
            Assert.That(XcodeCmpProduct.ProductFor(includeCmp, includeMeta), Is.EqualTo(product));
        }

        [TestCase(true, true, "EzoicAdsSDK")]
        [TestCase(false, true, "EzoicAdsSDKWithoutCMP")]
        [TestCase(true, false, "EzoicAdsSDKNoMeta")]
        [TestCase(false, false, "EzoicAdsSDKWithoutCMPNoMeta")]
        public void FromWhatEdmAdds_LinksTheProductForTheSettings(bool includeCmp, bool includeMeta, string product)
        {
            string fixture = Fixture();
            bool isDefault = product == "EzoicAdsSDK";

            XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(fixture, includeCmp, includeMeta);

            string expected = WithDistProduct(fixture, "EzoicAdsSDK", product);
            Assert.That(expected == fixture, Is.EqualTo(isDefault));
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Product, Is.EqualTo(product));
            Assert.That(result.Switched, Is.EqualTo(isDefault ? 0 : 1));
            Assert.That(result.AlreadyWanted, Is.EqualTo(isDefault ? 1 : 0));
            Assert.That(result.Text, Is.EqualTo(expected));
            Assert.That(result.Text, Does.Contain("productName = " + product + ";"));
        }

        [TestCase(true, true)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(false, false)]
        public void FromEveryAdsProduct_LinksTheProductForTheSettings_Idempotently(bool includeCmp, bool includeMeta)
        {
            string fixture = Fixture();
            string wanted = XcodeCmpProduct.ProductFor(includeCmp, includeMeta);
            foreach (string start in AdsProducts)
            {
                string project = WithDistProduct(fixture, "EzoicAdsSDK", start);

                XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(project, includeCmp, includeMeta);

                Assert.That(result.Text, Is.EqualTo(WithDistProduct(fixture, "EzoicAdsSDK", wanted)), start + " -> " + wanted);
                Assert.That(result.Switched, Is.EqualTo(start == wanted ? 0 : 1), start + " -> " + wanted);
                Assert.That(result.AlreadyWanted, Is.EqualTo(start == wanted ? 1 : 0), start + " -> " + wanted);

                XcodeCmpProduct.Result again = XcodeCmpProduct.Apply(result.Text, includeCmp, includeMeta);
                Assert.That(again.Switched, Is.EqualTo(0), start + " -> " + wanted + ", again");
                Assert.That(again.Text, Is.EqualTo(result.Text), start + " -> " + wanted + ", again");
            }
        }

        [TestCase(true, true)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(false, false)]
        public void OnlyWholeProductNames_AnotherProductStartingWithEzoicAdsSDKStays(bool includeCmp, bool includeMeta)
        {
            // EzoicAdsSDK is a prefix of the other ads products; an unknown product that shares
            // the prefix isn't one of them.
            string project = WithDistProduct(Fixture(), "EzoicAdsSDK", "EzoicAdsSDKPreview");

            XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(project, includeCmp, includeMeta);

            Assert.That(result.Switched, Is.EqualTo(0));
            Assert.That(result.AlreadyWanted, Is.EqualTo(0));
            Assert.That(result.Text, Is.SameAs(project));
        }

        [Test]
        public void MetaOff_AComment_NamingALongerProduct_IsNotRewritten()
        {
            // "/* EzoicAdsSDKNoMeta */" must not be read as "/* EzoicAdsSDK */" plus a suffix.
            string fixture = Fixture();
            string project = WithDistProduct(fixture, "EzoicAdsSDK", "EzoicAdsSDKNoMeta");

            XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(project, includeCmp: true, includeMeta: false);

            Assert.That(result.Switched, Is.EqualTo(0));
            Assert.That(result.AlreadyWanted, Is.EqualTo(1));
            Assert.That(result.Text, Is.SameAs(project));
            Assert.That(result.Text, Does.Contain(DistDependency + " /* EzoicAdsSDKNoMeta */"));
            Assert.That(result.Text, Does.Contain(DistBuildFile + " /* EzoicAdsSDKNoMeta in Frameworks */"));
        }

        [Test]
        public void MetaOff_LeavesTheStandaloneCmpProductAndOtherPackagesAlone()
        {
            string fixture = Fixture().Replace(
                "/* End XCSwiftPackageProductDependency section */",
                "\t\tCE3F4A5B6C7D8E9F0A1B2C3D /* EzoicCmpSDK */ = {\n\t\t\tisa = XCSwiftPackageProductDependency;\n\t\t\tpackage = 0F1A2B3C4D5E6F7A8B9C0D1E /* XCRemoteSwiftPackageReference \"ezoic-swift-sdk-dist\" */;\n\t\t\tproductName = EzoicCmpSDK;\n\t\t};\n/* End XCSwiftPackageProductDependency section */");

            XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(fixture, includeCmp: false, includeMeta: false);

            Assert.That(result.Switched, Is.EqualTo(1));
            Assert.That(result.Text, Does.Contain("productName = EzoicCmpSDK;"));
            Assert.That(result.Text, Does.Contain("CE3F4A5B6C7D8E9F0A1B2C3D /* EzoicCmpSDK */"));
            Assert.That(result.Text, Does.Contain(
                "AD1E2F3A4B5C6D7E8F9A0B1C /* EzoicAdsSDK */ = {\n\t\t\tisa = XCSwiftPackageProductDependency;\n\t\t\tpackage = 1A2B3C4D5E6F7A8B9C0D1E2F /* XCRemoteSwiftPackageReference \"someone-elses-fork\" */;\n\t\t\tproductName = EzoicAdsSDK;"));
            Assert.That(result.Text, Does.Contain("productName = EzoicAdsSDKWithoutCMPNoMeta;"));
        }

        [Test]
        public void BothOn_AfterBothOff_RestoresWhatEdmAdded()
        {
            string fixture = Fixture();
            string off = XcodeCmpProduct.Apply(fixture, includeCmp: false, includeMeta: false).Text;

            XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(off, includeCmp: true, includeMeta: true);

            Assert.That(result.Switched, Is.EqualTo(1));
            Assert.That(result.Text, Is.EqualTo(fixture));
        }
    }
}
