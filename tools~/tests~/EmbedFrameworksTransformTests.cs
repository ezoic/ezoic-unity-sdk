using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ezoic.Ads.Editor;
using NUnit.Framework;

namespace Ezoic.Unity.Tests
{
    // XcodeEmbedFrameworks (Editor/EzoicCmpProjectTransforms.cs): the dist package's dynamic
    // frameworks (InMobiSDK, DTBiOSSDK, OMSDK_Prebidorg) must be embedded in Unity's app target,
    // because Xcode only embeds them for a target that links the package and EDM links it to
    // UnityFramework. Without them the app stops at launch on a device.
    public class EmbedFrameworksTransformTests
    {
        private const string AppTarget = "1D6058900D05DD3D006BFB54";
        private const string EmbedPhase = "9D863A292178BA6A0055A9E6";
        private const string MainGroup = "29B97314FDCFA39411CA2CEA";

        private static readonly string[] Dynamic = { "InMobiSDK.framework", "DTBiOSSDK.framework", "OMSDK_Prebidorg.framework" };

        private static string Fixture()
        {
            return File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "unity-app-edm-spm.pbxproj"));
        }

        // The frameworks the app target's Embed Frameworks phases copy, signed on copy, from the
        // build products folder, each also in the main group.
        private static List<string> EmbeddedInApp(string pbxproj)
        {
            Dictionary<string, PbxValue> objects = PbxParser.ParseObjects(pbxproj);
            var mainGroup = objects[MainGroup].Entries["children"].Items.Select(i => i.Text).ToList();
            var embedded = new List<string>();
            foreach (PbxValue phaseId in objects[AppTarget].Entries["buildPhases"].Items)
            {
                PbxValue phase = objects[phaseId.Text];
                if (phase.Isa != "PBXCopyFilesBuildPhase" || phase.Scalar("dstSubfolderSpec") != "10")
                {
                    continue;
                }

                foreach (PbxValue file in phase.Entries["files"].Items)
                {
                    PbxValue buildFile = objects[file.Text];
                    PbxValue fileRef = objects[buildFile.Scalar("fileRef")];
                    string path = fileRef.Scalar("path");
                    Assert.That(fileRef.Scalar("sourceTree"), Is.EqualTo("BUILT_PRODUCTS_DIR"), path);
                    Assert.That(pbxproj, Does.Contain(file.Text + " /* " + path + " in Embed Frameworks */ = {isa = PBXBuildFile; fileRef = " +
                                                      buildFile.Scalar("fileRef") + " /* " + path + " */; settings = {ATTRIBUTES = (CodeSignOnCopy, RemoveHeadersOnCopy, ); }; };"), path);
                    if (path != "UnityFramework.framework")
                    {
                        Assert.That(mainGroup, Does.Contain(buildFile.Scalar("fileRef")), path + " is in the main group");
                    }

                    embedded.Add(path);
                }
            }

            return embedded;
        }

        [Test]
        public void EmbedsTheDynamicFrameworks_AfterUnityFramework_InTheAppTarget()
        {
            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(Fixture());

            Assert.That(result.Error, Is.Null);
            Assert.That(result.AdsProductLinked, Is.True);
            Assert.That(result.AppTargetFound, Is.True);
            Assert.That(result.Added, Is.EqualTo(Dynamic));
            Assert.That(EmbeddedInApp(result.Text), Is.EqualTo(new[] { "UnityFramework.framework" }.Concat(Dynamic)));
            Assert.That(result.Text, Does.Contain(
                "\t\t\tfiles = (\n\t\t\t\t9D863A272178BA6A0055A9E6 /* UnityFramework.framework in Embed Frameworks */,\n\t\t\t\t"));
        }

        [Test]
        public void IsIdempotent()
        {
            string once = XcodeEmbedFrameworks.Apply(Fixture()).Text;

            XcodeEmbedFrameworks.Result again = XcodeEmbedFrameworks.Apply(once);

            Assert.That(again.Added, Is.Empty);
            Assert.That(again.AlreadyEmbedded, Is.EqualTo(3));
            Assert.That(again.Text, Is.SameAs(once));
        }

        [TestCase(true, true)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(false, false)]
        public void EveryAdsProduct_GetsThemEmbedded(bool includeCmp, bool includeMeta)
        {
            // InMobi is in every ads product, the …NoMeta ones too.
            string switched = XcodeCmpProduct.Apply(Fixture(), includeCmp, includeMeta).Text;

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(switched);

            Assert.That(result.Added, Is.EqualTo(Dynamic));
            Assert.That(XcodeCmpProduct.Apply(result.Text, includeCmp, includeMeta).Switched, Is.EqualTo(0));
        }

        [Test]
        public void AddsOnlyTheMissingOnes()
        {
            string withInMobi = XcodeEmbedFrameworks.Apply(Fixture()).Text;
            // Take DTBiOSSDK and OMSDK_Prebidorg back out of the phase: only they come back.
            Dictionary<string, PbxValue> objects = PbxParser.ParseObjects(withInMobi);
            string partial = withInMobi;
            foreach (PbxValue file in objects[EmbedPhase].Entries["files"].Items)
            {
                string comment = withInMobi.Substring(file.Start, withInMobi.IndexOf(",\n", file.Start) - file.Start);
                if (comment.Contains("DTBiOSSDK") || comment.Contains("OMSDK_Prebidorg"))
                {
                    partial = partial.Replace("\t\t\t\t" + comment + ",\n", string.Empty);
                }
            }

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(partial);

            Assert.That(result.Added, Is.EqualTo(new[] { "DTBiOSSDK.framework", "OMSDK_Prebidorg.framework" }));
            Assert.That(result.AlreadyEmbedded, Is.EqualTo(1));
            Assert.That(EmbeddedInApp(result.Text), Is.EquivalentTo(new[] { "UnityFramework.framework" }.Concat(Dynamic)));
        }

        [Test]
        public void WithoutAnEmbedPhase_AddsOne()
        {
            string project = Fixture().Replace("\t\t\t\t" + EmbedPhase + " /* Embed Frameworks */,\n", string.Empty);

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(project);

            Assert.That(result.Added, Is.EqualTo(Dynamic));
            Assert.That(EmbeddedInApp(result.Text), Is.EqualTo(Dynamic));
            Assert.That(result.Text, Does.Contain("name = \"Embed Frameworks\";\n\t\t\trunOnlyForDeploymentPostprocessing = 0;\n\t\t};"));
            Assert.That(XcodeEmbedFrameworks.Apply(result.Text).Text, Is.SameAs(result.Text));
        }

        [Test]
        public void ArraysWithoutATrailingComma_StayValid()
        {
            string project = Fixture()
                .Replace("files = (\n\t\t\t\t9D863A272178BA6A0055A9E6 /* UnityFramework.framework in Embed Frameworks */,\n\t\t\t);",
                         "files = (9D863A272178BA6A0055A9E6 /* UnityFramework.framework in Embed Frameworks */);")
                .Replace("19C28FACFE9D520D11CA2CBB /* Products */,\n\t\t\t);", "19C28FACFE9D520D11CA2CBB /* Products */\n\t\t\t);");

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(project);

            Assert.That(result.Added, Is.EqualTo(Dynamic));
            Assert.That(EmbeddedInApp(result.Text), Is.EqualTo(new[] { "UnityFramework.framework" }.Concat(Dynamic)));
        }

        [Test]
        public void AppTargetLinkingTheAdsProductItself_ChangesNothing()
        {
            // Xcode embeds a package's dynamic frameworks for an app target that links it; embedding
            // them again would copy each twice.
            string project = Fixture().Replace(
                "9D863A282178BA6A0055A9E6 /* UnityFramework.framework in Frameworks */,\n",
                "9D863A282178BA6A0055A9E6 /* UnityFramework.framework in Frameworks */,\n\t\t\t\t5A1C2E3F4B5D6E7F8A9B0C1D /* EzoicAdsSDK in Frameworks */,\n");

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(project);

            Assert.That(result.AppLinksAdsProduct, Is.True);
            Assert.That(result.Added, Is.Empty);
            Assert.That(result.Text, Is.SameAs(project));
        }

        [Test]
        public void WithoutAnAdsProduct_ChangesNothing()
        {
            // The standalone CMP product links no dynamic framework.
            string project = Fixture().Replace("productName = EzoicAdsSDK;", "productName = EzoicCmpSDK;");

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(project);

            Assert.That(result.AdsProductLinked, Is.False);
            Assert.That(result.Added, Is.Empty);
            Assert.That(result.Text, Is.SameAs(project));
        }

        [Test]
        public void TheAdsProductOfAnotherPackage_ChangesNothing()
        {
            string project = Fixture().Replace("https://github.com/ezoic/ezoic-swift-sdk-dist.git", "https://example.com/someone/ads-fork.git");

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(project);

            Assert.That(result.AdsProductLinked, Is.False);
            Assert.That(result.Text, Is.SameAs(project));
        }

        [Test]
        public void WithoutTheUnityIPhoneTarget_ReportsIt_AndChangesNothing()
        {
            string project = Fixture().Replace("name = \"Unity-iPhone\";", "name = \"My-Game\";");

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(project);

            Assert.That(result.AdsProductLinked, Is.True);
            Assert.That(result.AppTargetFound, Is.False);
            Assert.That(result.Error, Is.Null);
            Assert.That(result.Text, Is.SameAs(project));
        }

        [Test]
        public void Malformed_ReportsAnError_AndChangesNothing()
        {
            string project = Fixture().Replace("rootObject = ", "rootObject = (");

            XcodeEmbedFrameworks.Result result = XcodeEmbedFrameworks.Apply(project);

            Assert.That(result.Error, Is.Not.Null);
            Assert.That(result.Text, Is.SameAs(project));
        }
    }
}
