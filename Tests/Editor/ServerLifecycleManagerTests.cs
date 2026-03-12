using NUnit.Framework;
using UnityEditor;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class ServerLifecycleManagerTests
    {
        // -----------------------------------------------------------------------
        // EditorPrefs persistence keys
        // -----------------------------------------------------------------------

        [Test]
        public void EditorPrefs_WasRunningKey_DefaultsToFalse()
        {
            // Ensure the "was running" key defaults to false when not set,
            // so the server does not spuriously auto-restart.
            EditorPrefs.DeleteKey("unichan_was_running");

            var wasRunning = EditorPrefs.GetBool("unichan_was_running", false);

            Assert.IsFalse(wasRunning);
        }

        [Test]
        public void EditorPrefs_WasRunningKey_CanBeSetAndRead()
        {
            EditorPrefs.SetBool("unichan_was_running", true);

            var wasRunning = EditorPrefs.GetBool("unichan_was_running", false);

            Assert.IsTrue(wasRunning);

            // Cleanup
            EditorPrefs.DeleteKey("unichan_was_running");
        }

        [Test]
        public void EditorPrefs_PortKey_CanBeSetAndRead()
        {
            EditorPrefs.SetInt("unichan_port", 8095);

            var port = EditorPrefs.GetInt("unichan_port", 0);

            Assert.AreEqual(8095, port);

            // Cleanup
            EditorPrefs.DeleteKey("unichan_port");
        }

        [Test]
        public void EditorPrefs_PortKey_DefaultsToZero()
        {
            EditorPrefs.DeleteKey("unichan_port");

            var port = EditorPrefs.GetInt("unichan_port", 0);

            Assert.AreEqual(0, port);
        }

        // -----------------------------------------------------------------------
        // AutoStart preference
        // -----------------------------------------------------------------------

        [Test]
        public void EditorPrefs_AutoStartKey_DefaultsToTrue()
        {
            EditorPrefs.DeleteKey("unichan_auto_start");

            var autoStart = EditorPrefs.GetBool("unichan_auto_start", true);

            Assert.IsTrue(autoStart);
        }

        [Test]
        public void EditorPrefs_AutoStartKey_CanBeDisabled()
        {
            EditorPrefs.SetBool("unichan_auto_start", false);

            var autoStart = EditorPrefs.GetBool("unichan_auto_start", true);

            Assert.IsFalse(autoStart);

            // Cleanup -- restore default
            EditorPrefs.DeleteKey("unichan_auto_start");
        }
    }
}
