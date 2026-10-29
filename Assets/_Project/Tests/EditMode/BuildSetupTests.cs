using System.IO;
using NUnit.Framework;
using SatsangSpark.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SatsangSpark.Tests
{
    /// <summary>
    /// Android build failures of 28–29 Oct 2026 ("ManagedStripped failed", "Fatal error in Unity CIL Linker ... Out of
    /// memory", Gradle hs_err "insufficient memory"): the cause was free memory, not stripping. Builds now stop early
    /// with a clear message, and stripping is "Low" with our own code preserved.
    /// </summary>
    public class BuildSetupTests
    {
        static string Root => Path.GetDirectoryName(Application.dataPath);

        [Test]
        public void LowFreeMemory_StopsTheBuildWithAClearMessage()
        {
            var message = BuildMemory.Problem(freeCommitGb: 0.9, totalRamGb: 7.8);
            Assert.IsNotNull(message);
            StringAssert.Contains("0.9 GB left", message);
            StringAssert.Contains("Close other programs", message);
            StringAssert.Contains("Deleting Library/Bee is not needed", message);
            Assert.IsNull(BuildMemory.Problem(BuildMemory.MinFreeCommitGb, 7.8), "enough memory: no message");
            Assert.IsNull(BuildMemory.Problem(12, 16));
            Assert.IsNull(BuildMemory.Problem(0, 0), "unknown (not Windows): no check");
        }

        [Test]
        public void Stripping_IsLowOnAndroidAndIos_OurCodePreserved()
        {
            Assert.AreEqual(ManagedStrippingLevel.Low, BuildChecks.Stripping);
            BuildChecks.UseLowStripping();
            Assert.AreEqual(ManagedStrippingLevel.Low, PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android));
            Assert.AreEqual(ManagedStrippingLevel.Low, PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.iOS));
            Assert.AreNotEqual(ManagedStrippingLevel.Disabled, BuildChecks.Stripping, "stripping stays on");

            var link = File.ReadAllText(Path.Combine(Application.dataPath, "link.xml"));
            StringAssert.Contains("<assembly fullname=\"Project.Runtime\" preserve=\"all\" />", link, "Newtonsoft fills our models by reflection");
        }

        [Test]
        public void CrashDumpsAndBuilds_AreGitIgnored()
        {
            var ignore = File.ReadAllText(Path.Combine(Root, ".gitignore"));
            StringAssert.Contains("hs_err_pid*.log", ignore);
            StringAssert.Contains("replay_pid*.log", ignore);
            StringAssert.Contains("/Builds/", ignore);
        }
    }
}
