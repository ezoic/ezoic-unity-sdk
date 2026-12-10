using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ezoic.Ads.Editor
{
    /// <summary>
    /// Project settings of the Ezoic Ads package, under <b>Project Settings → Ezoic</b>. They are
    /// stored in <c>ProjectSettings/EzoicAdsSettings.json</c>, so they go into version control with
    /// the rest of the project settings. Build scripts can set them too, before
    /// <c>BuildPipeline.BuildPlayer</c>:
    /// <code>Ezoic.Ads.Editor.EzoicAdsSettings.IncludeCmp = false;
    /// Ezoic.Ads.Editor.EzoicAdsSettings.IncludeMetaAudienceNetwork = false;</code>
    /// </summary>
    public static class EzoicAdsSettings
    {
        internal const string SettingsPath = "ProjectSettings/EzoicAdsSettings.json";

        [Serializable]
        private sealed class Data
        {
            public bool includeCmp = true;
            public bool includeMetaAudienceNetwork = true;
        }

        /// <summary>
        /// Whether Android and iOS builds include the Ezoic CMP (the built-in consent dialog).
        /// Default <c>true</c>. Turn it off only if you use another CMP: the build then leaves the
        /// CMP's native code out of the app (Android: a Gradle exclude of
        /// <c>com.ezoic.sdk:ezoic-cmp-sdk</c>; iOS: the <c>EzoicAdsSDKWithoutCMP</c> Swift package
        /// product instead of <c>EzoicAdsSDK</c>). Also set <c>CmpEnabled = false</c> in your
        /// <c>EzoicConfiguration</c>. Don't turn it off in a project that also
        /// has the <c>com.ezoic.cmp-sdk</c> package: that package needs the CMP.
        /// </summary>
        public static bool IncludeCmp
        {
            get { return Load().includeCmp; }
            set
            {
                Data data = Load();
                if (data.includeCmp == value && File.Exists(SettingsPath))
                {
                    return;
                }

                data.includeCmp = value;
                Save(data);
            }
        }

        /// <summary>
        /// Whether Android and iOS builds include Meta Audience Network, which bids in Ezoic's
        /// Google Ad Manager auctions (GAM SDK Bidding) through Google's Meta mediation adapter.
        /// Default <c>true</c>; it serves nothing until Ezoic has mapped your ad units to Meta in
        /// Google Ad Manager. Turn it off to leave Meta's code out of the app (Android: a Gradle
        /// exclude of <c>com.google.ads.mediation:facebook</c> and
        /// <c>com.facebook.android:audience-network-sdk</c>; iOS: the <c>EzoicAdsSDKNoMeta</c> or
        /// <c>EzoicAdsSDKWithoutCMPNoMeta</c> Swift package product). Apps whose primary audience
        /// is children under 13 must turn it off (Meta's COPPA policy).
        /// </summary>
        public static bool IncludeMetaAudienceNetwork
        {
            get { return Load().includeMetaAudienceNetwork; }
            set
            {
                Data data = Load();
                if (data.includeMetaAudienceNetwork == value && File.Exists(SettingsPath))
                {
                    return;
                }

                data.includeMetaAudienceNetwork = value;
                Save(data);
            }
        }

        private static void Save(Data data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            File.WriteAllText(SettingsPath, JsonUtility.ToJson(data, true) + "\n");
        }

        private static Data Load()
        {
            var data = new Data();
            if (!File.Exists(SettingsPath))
            {
                return data;
            }

            try
            {
                JsonUtility.FromJsonOverwrite(File.ReadAllText(SettingsPath), data);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Ezoic Ads: could not read " + SettingsPath + " (" + e.Message +
                                 "); using the default settings.");
            }

            return data;
        }

        [SettingsProvider]
        private static SettingsProvider CreateProvider()
        {
            return new SettingsProvider("Project/Ezoic", SettingsScope.Project)
            {
                label = "Ezoic",
                keywords = new[] { "Ezoic", "CMP", "consent", "GDPR", "TCF", "Meta", "Audience Network", "COPPA" },
                guiHandler = _ =>
                {
                    EditorGUILayout.Space();
                    bool include = EditorGUILayout.Toggle(
                        new GUIContent("Include Ezoic CMP",
                            "Builds the Ezoic consent dialog (CMP) into Android and iOS apps. Turn off only if you use another CMP."),
                        IncludeCmp);
                    if (include != IncludeCmp)
                    {
                        IncludeCmp = include;
                    }

                    EditorGUILayout.HelpBox(include
                            ? "The Ezoic CMP is built into Android and iOS apps. It shows the consent dialog " +
                              "while EzoicConfiguration.CmpEnabled is true (the default)."
                            : "Android and iOS builds leave the Ezoic CMP out: Gradle excludes " +
                              "com.ezoic.sdk:ezoic-cmp-sdk, and Xcode links the EzoicAdsSDKWithoutCMP Swift package " +
                              "product instead of EzoicAdsSDK. Also set EzoicConfiguration.CmpEnabled = false and pass " +
                              "your CMP's consent with SetGDPRConsent / SetGPPConsent. EzoicAds.IsBuiltInCmpIncluded " +
                              "reads false in these apps. Don't use this with the com.ezoic.cmp-sdk package. " +
                              "After changing it, build iOS with Replace, not Append.",
                        MessageType.Info);

                    EditorGUILayout.Space();
                    bool includeMeta = EditorGUILayout.Toggle(
                        new GUIContent("Include Meta Audience Network",
                            "Lets Meta Audience Network bid in Ezoic's Google Ad Manager auctions. Turn off for apps whose primary audience is children under 13."),
                        IncludeMetaAudienceNetwork);
                    if (includeMeta != IncludeMetaAudienceNetwork)
                    {
                        IncludeMetaAudienceNetwork = includeMeta;
                    }

                    EditorGUILayout.HelpBox(includeMeta
                            ? "Meta Audience Network is built into Android and iOS apps and bids through Google Ad " +
                              "Manager once Ezoic has mapped your ad units to Meta. On iOS, add Meta's SKAdNetwork IDs " +
                              "(v9wttpbfk9.skadnetwork, n38lu8286q.skadnetwork) to Info.plist. Apps whose primary " +
                              "audience is children under 13 must turn this off (Meta's COPPA policy)."
                            : "Android and iOS builds leave Meta Audience Network out: Gradle excludes " +
                              "com.google.ads.mediation:facebook and com.facebook.android:audience-network-sdk, and Xcode " +
                              "links the " + (include ? "EzoicAdsSDKNoMeta" : "EzoicAdsSDKWithoutCMPNoMeta") +
                              " Swift package product. After changing it, build iOS with Replace, not Append.",
                        MessageType.Info);
                },
            };
        }
    }
}
