using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Ezoic.Ads.Editor
{
    /// <summary>
    /// Applies <see cref="EzoicAdsSettings.IncludeCmp"/> and
    /// <see cref="EzoicAdsSettings.IncludeMetaAudienceNetwork"/> to Android and iOS builds.
    /// <list type="bullet">
    /// <item>Android: after Unity generates the Gradle project, adds (setting off) or removes
    /// (setting on) <c>configurations.all { exclude group: 'com.ezoic.sdk', module: 'ezoic-cmp-sdk' }</c>
    /// for the CMP, and <c>configurations.all { exclude group: 'com.google.ads.mediation', module: 'facebook';
    /// exclude group: 'com.facebook.android', module: 'audience-network-sdk' }</c> for Meta, in
    /// <c>unityLibrary/build.gradle</c> and <c>launcher/build.gradle</c>.</item>
    /// <item>iOS: after the External Dependency Manager's iOS Resolver has added the
    /// <c>ezoic-swift-sdk-dist</c> Swift package (its post-process step runs at order 35), links
    /// the ads product for the two settings instead of <c>EzoicAdsSDK</c>:
    /// <c>EzoicAdsSDKWithoutCMP</c> (CMP off), <c>EzoicAdsSDKNoMeta</c> (Meta off) or
    /// <c>EzoicAdsSDKWithoutCMPNoMeta</c> (both off). With both on it switches a previous build's
    /// product back to <c>EzoicAdsSDK</c>. With any settings it then embeds the package's dynamic
    /// frameworks (InMobi, Amazon, Prebid's Open Measurement SDK) in the <c>Unity-iPhone</c> app
    /// target, which Xcode doesn't do for a package linked only by <c>UnityFramework</c>
    /// (<see cref="XcodeEmbedFrameworks"/>).</item>
    /// </list>
    /// With both settings on (the default) Android builds are left exactly as Unity and EDM wrote them.
    /// </summary>
    public sealed class EzoicCmpBuildProcessor : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        /// <summary>
        /// After every EDM iOS Resolver step (refresh 10 … Swift packages 35 … pods 50, deps 60).
        /// </summary>
        internal const int IosPostProcessOrder = 100;

        private const string LogPrefix = "Ezoic Ads: ";

        // Assembly of the standalone com.ezoic.cmp-sdk package (Ezoic.Cmp.asmdef).
        private const string StandaloneCmpAssembly = "Ezoic.Cmp";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            BuildTarget target = report.summary.platform;
            if (target != BuildTarget.Android && target != BuildTarget.iOS)
            {
                return;
            }

            if (!EzoicAdsSettings.IncludeMetaAudienceNetwork)
            {
                Debug.Log(LogPrefix + "\"Include Meta Audience Network\" is off: this " + target +
                          " build leaves Meta Audience Network out.");
            }

            if (EzoicAdsSettings.IncludeCmp)
            {
                return;
            }

            if (StandaloneCmpPackageInstalled())
            {
                throw new BuildFailedException(LogPrefix +
                    "\"Include Ezoic CMP\" is off (Project Settings > Ezoic), but the project also has the " +
                    "com.ezoic.cmp-sdk package, which needs the Ezoic CMP. Remove that package, or turn " +
                    "\"Include Ezoic CMP\" back on.");
            }

            Debug.Log(LogPrefix + "\"Include Ezoic CMP\" is off: this " + target +
                      " build leaves the Ezoic CMP out. Set EzoicConfiguration.CmpEnabled = false and pass your CMP's consent to the SDK.");
        }

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            bool includeCmp = EzoicAdsSettings.IncludeCmp;
            bool includeMeta = EzoicAdsSettings.IncludeMetaAudienceNetwork;
            string root = Path.GetFullPath(Path.Combine(unityLibraryPath, ".."));

            // EDM's Android Resolver can copy the libraries into the project as .aar files
            // instead of patching Gradle; a Gradle exclude can't remove a copied file.
            if (!includeCmp)
            {
                ThrowIfCopied(root, "*" + GradleCmpExclusion.Module + "*.aar", "Include Ezoic CMP", "the CMP library",
                    "the copied com.ezoic.sdk.ezoic-cmp-sdk .aar");
            }

            if (!includeMeta)
            {
                ThrowIfCopied(root, "*" + GradleMetaExclusion.AdapterGroup + "." + GradleMetaExclusion.AdapterModule + "*.aar",
                    "Include Meta Audience Network", "Google's Meta adapter",
                    "the copied com.google.ads.mediation.facebook and com.facebook.android.audience-network-sdk .aar files");
                ThrowIfCopied(root, "*" + GradleMetaExclusion.SdkModule + "*.aar",
                    "Include Meta Audience Network", "the Meta Audience Network SDK",
                    "the copied com.google.ads.mediation.facebook and com.facebook.android.audience-network-sdk .aar files");
            }

            int changed = 0;
            foreach (string module in new[] { unityLibraryPath, Path.Combine(root, "launcher") })
            {
                changed += ApplyToGradleModule(module, includeCmp, includeMeta) ? 1 : 0;
            }

            if (!includeCmp || !includeMeta)
            {
                string what = !includeCmp && !includeMeta ? "the Ezoic CMP and Meta Audience Network"
                    : !includeCmp ? "com.ezoic.sdk:ezoic-cmp-sdk"
                    : "Meta Audience Network (com.google.ads.mediation:facebook, com.facebook.android:audience-network-sdk)";
                Debug.Log(LogPrefix + "excluded " + what + " from the Gradle project (" +
                          (changed > 0 ? "updated " + changed + " build file(s)" : "already excluded") + ").");
            }
        }

        private static void ThrowIfCopied(string gradleRoot, string pattern, string setting, string library, string toDelete)
        {
            string copied = FindCopiedLibrary(gradleRoot, pattern);
            if (copied != null)
            {
                throw new BuildFailedException(LogPrefix +
                    "\"" + setting + "\" is off, but the Android project has " + library + " as a file (" +
                    copied + "). Let the External Dependency Manager's Android Resolver patch " +
                    "mainTemplate.gradle (Custom Main Gradle Template on) instead of copying libraries " +
                    "into Assets/Plugins/Android, delete " + toDelete + ", and build again.");
            }
        }

        /// <summary>An .aar matching <paramref name="pattern"/> in the generated project, outside Gradle build output.</summary>
        private static string FindCopiedLibrary(string gradleRoot, string pattern)
        {
            string separator = Path.DirectorySeparatorChar.ToString();
            foreach (string file in Directory.GetFiles(gradleRoot, pattern, SearchOption.AllDirectories))
            {
                string relative = file.Substring(gradleRoot.Length);
                if (relative.IndexOf(separator + "build" + separator, StringComparison.Ordinal) < 0)
                {
                    return file;
                }
            }

            return null;
        }

        private static bool ApplyToGradleModule(string modulePath, bool includeCmp, bool includeMeta)
        {
            string groovy = Path.Combine(modulePath, "build.gradle");
            string kotlin = Path.Combine(modulePath, "build.gradle.kts");
            bool kotlinDsl = !File.Exists(groovy) && File.Exists(kotlin);
            string path = kotlinDsl ? kotlin : groovy;
            if (!File.Exists(path))
            {
                if (!includeCmp || !includeMeta)
                {
                    Debug.LogWarning(LogPrefix + "no " + groovy + " to apply the Ezoic exclusions to.");
                }

                return false;
            }

            string before = File.ReadAllText(path);
            string after = GradleEzoicExclusions.Apply(before, includeCmp, includeMeta, kotlinDsl);
            if (after == before)
            {
                return false;
            }

            File.WriteAllText(path, after);
            return true;
        }

        [PostProcessBuild(IosPostProcessOrder)]
        public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS)
            {
                return;
            }

            bool includeCmp = EzoicAdsSettings.IncludeCmp;
            bool includeMeta = EzoicAdsSettings.IncludeMetaAudienceNetwork;
            bool defaults = includeCmp && includeMeta;
            string wanted = XcodeCmpProduct.ProductFor(includeCmp, includeMeta);
            string settings = "\"Include Ezoic CMP\" is " + (includeCmp ? "on" : "off") +
                              ", \"Include Meta Audience Network\" is " + (includeMeta ? "on" : "off");
            string pbxproj = Path.Combine(pathToBuiltProject, "Unity-iPhone.xcodeproj", "project.pbxproj");
            if (!File.Exists(pbxproj))
            {
                if (!defaults)
                {
                    Debug.LogWarning(LogPrefix + "no " + pbxproj + "; link the " + wanted + " Swift package product yourself.");
                }

                return;
            }

            string before = File.ReadAllText(pbxproj);
            XcodeCmpProduct.Result result = XcodeCmpProduct.Apply(before, includeCmp, includeMeta);
            if (result.Error != null)
            {
                if (defaults)
                {
                    // The app would stop at launch without the embedded frameworks: say so loudly,
                    // but keep the build (the frameworks can be embedded by hand in Xcode).
                    Debug.LogError(LogPrefix + "could not read the Xcode project (" + result.Error + "). " + EmbedByHand);
                    return;
                }

                throw new BuildFailedException(LogPrefix + settings + ", but the Xcode project could not be read (" +
                                               result.Error + "). In Xcode, link the " + wanted +
                                               " product of ezoic-swift-sdk-dist instead of " + XcodeCmpProduct.WithCmp + ".");
            }

            if (result.Switched > 0)
            {
                Debug.Log(LogPrefix + "the Xcode project now links " + wanted + " (" + settings + ").");
            }

            EmbedDynamicFrameworks(pbxproj, before, result.Text);

            if (result.Switched > 0 && result.AlreadyWanted > 0)
            {
                Debug.LogWarning(LogPrefix + "the Xcode project lists the " + wanted +
                                 " product more than once. Build with Replace (not Append) after changing \"Include Ezoic CMP\" " +
                                 "or \"Include Meta Audience Network\".");
            }

            if (!defaults && result.Switched == 0 && result.AlreadyWanted == 0)
            {
                Debug.LogWarning(LogPrefix + settings + ", but the Xcode project doesn't link an Ezoic ads product of ezoic-swift-sdk-dist" +
                                 (result.DistPackageFound ? "" : " (the package isn't in the project: is Swift Package Manager Integration on in EDM's iOS Resolver?)") +
                                 ". If you add the package yourself, add the " + wanted + " product.");
            }
        }

        /// <summary>
        /// Embeds the ads product's dynamic frameworks in the app target and writes the project when
        /// it differs from <paramref name="original"/>.
        /// </summary>
        private static void EmbedDynamicFrameworks(string pbxproj, string original, string text)
        {
            XcodeEmbedFrameworks.Result embed = XcodeEmbedFrameworks.Apply(text);
            if (embed.Error != null)
            {
                Debug.LogError(LogPrefix + "could not embed the Ezoic SDK's dynamic frameworks (" + embed.Error + "). " + EmbedByHand);
            }
            else if (embed.Added.Count > 0)
            {
                Debug.Log(LogPrefix + "embedded " + string.Join(", ", embed.Added) + " in the " +
                          XcodeEmbedFrameworks.AppTargetName + " target.");
            }
            else if (embed.AdsProductLinked && !embed.AppTargetFound)
            {
                Debug.LogError(LogPrefix + "the Xcode project has no " + XcodeEmbedFrameworks.AppTargetName +
                               " application target to embed the Ezoic SDK's dynamic frameworks in. " + EmbedByHand);
            }

            string updated = embed.Error != null ? text : embed.Text;
            if (updated != original)
            {
                File.WriteAllText(pbxproj, updated);
            }
        }

        private static string EmbedByHand =>
            "In Xcode, add " + string.Join(", ", XcodeEmbedFrameworks.Frameworks) + " from the build products folder to your app " +
            "target's Embed Frameworks build phase with Code Sign On Copy, or the app stops at launch on a device.";

        private static bool StandaloneCmpPackageInstalled()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == StandaloneCmpAssembly)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
