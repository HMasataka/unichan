using NUnit.Framework;
using Unichan.Editor.Server;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class EditorStateGuardTests
    {
        private EditorStateGuard _guard;

        [SetUp]
        public void SetUp()
        {
            _guard = new EditorStateGuard();
        }

        // -----------------------------------------------------------------------
        // Check: normal test environment should be stable
        // -----------------------------------------------------------------------

        [Test]
        public void Check_InNormalTestEnvironment_ReturnsNull()
        {
            // In a normal test runner environment, the editor should not be
            // compiling, playing, or updating.
            var result = _guard.Check();

            Assert.IsNull(result);
        }

        [Test]
        public void Check_ReturnsStringOrNull()
        {
            // Check should return either null (stable) or a non-empty reason string.
            var result = _guard.Check();

            if (result != null)
            {
                Assert.IsNotEmpty(result);
            }
        }
    }
}
