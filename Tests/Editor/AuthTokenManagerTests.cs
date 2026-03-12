using NUnit.Framework;
using Unichan.Editor.Security;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class AuthTokenManagerTests
    {
        private AuthTokenManager _manager;

        [SetUp]
        public void SetUp()
        {
            // Clear any stored token before each test
            UnityEditor.EditorPrefs.DeleteKey("unichan_auth_token");
            _manager = new AuthTokenManager();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEditor.EditorPrefs.DeleteKey("unichan_auth_token");
        }

        // -----------------------------------------------------------------------
        // Token length and format
        // -----------------------------------------------------------------------

        [Test]
        public void Initialize_GeneratesToken_WithLength43()
        {
            _manager.Initialize();

            var token = _manager.GetToken();

            Assert.IsNotNull(token);
            Assert.AreEqual(43, token.Length);
        }

        [Test]
        public void Initialize_GeneratedToken_ContainsOnlyBase64UrlCharacters()
        {
            _manager.Initialize();

            var token = _manager.GetToken();

            foreach (var ch in token)
            {
                bool isValid = (ch >= 'A' && ch <= 'Z') ||
                               (ch >= 'a' && ch <= 'z') ||
                               (ch >= '0' && ch <= '9') ||
                               ch == '-' || ch == '_';
                Assert.IsTrue(isValid, $"Character '{ch}' is not valid Base64url");
            }
        }

        // -----------------------------------------------------------------------
        // EditorPrefs persistence
        // -----------------------------------------------------------------------

        [Test]
        public void Initialize_WhenNoStoredToken_GeneratesNewToken()
        {
            _manager.Initialize();

            var token = _manager.GetToken();

            Assert.IsNotNull(token);
            Assert.IsNotEmpty(token);
        }

        [Test]
        public void Initialize_WhenStoredTokenExists_RestoresIt()
        {
            const string storedToken = "abc123stored_token_for_testing_purpose_here_x";
            UnityEditor.EditorPrefs.SetString("unichan_auth_token", storedToken);

            _manager.Initialize();

            Assert.AreEqual(storedToken, _manager.GetToken());
        }

        // -----------------------------------------------------------------------
        // ValidateToken
        // -----------------------------------------------------------------------

        [Test]
        public void ValidateToken_WithCorrectBearerToken_ReturnsTrue()
        {
            _manager.Initialize();
            var token = _manager.GetToken();

            var result = _manager.ValidateToken($"Bearer {token}");

            Assert.IsTrue(result);
        }

        [Test]
        public void ValidateToken_WithWrongToken_ReturnsFalse()
        {
            _manager.Initialize();

            var result = _manager.ValidateToken("Bearer wrongtoken");

            Assert.IsFalse(result);
        }

        [Test]
        public void ValidateToken_WithNullHeader_ReturnsFalse()
        {
            _manager.Initialize();

            var result = _manager.ValidateToken(null);

            Assert.IsFalse(result);
        }

        [Test]
        public void ValidateToken_WithEmptyHeader_ReturnsFalse()
        {
            _manager.Initialize();

            var result = _manager.ValidateToken(string.Empty);

            Assert.IsFalse(result);
        }

        [Test]
        public void ValidateToken_WithMissingBearerPrefix_ReturnsFalse()
        {
            _manager.Initialize();
            var token = _manager.GetToken();

            var result = _manager.ValidateToken(token);

            Assert.IsFalse(result);
        }

        [Test]
        public void ValidateToken_WithBasicAuthHeader_ReturnsFalse()
        {
            _manager.Initialize();
            var token = _manager.GetToken();

            var result = _manager.ValidateToken($"Basic {token}");

            Assert.IsFalse(result);
        }

        // -----------------------------------------------------------------------
        // RegenerateToken
        // -----------------------------------------------------------------------

        [Test]
        public void RegenerateToken_ProducesDifferentToken()
        {
            _manager.Initialize();
            var original = _manager.GetToken();

            _manager.RegenerateToken(8090);
            var regenerated = _manager.GetToken();

            // Statistically this will never be the same for 32 random bytes
            Assert.AreNotEqual(original, regenerated);
        }

        [Test]
        public void RegenerateToken_NewToken_HasLength43()
        {
            _manager.Initialize();

            _manager.RegenerateToken(8090);

            Assert.AreEqual(43, _manager.GetToken().Length);
        }

        [Test]
        public void RegenerateToken_UpdatesEditorPrefs()
        {
            _manager.Initialize();

            _manager.RegenerateToken(8090);
            var newToken = _manager.GetToken();

            var stored = UnityEditor.EditorPrefs.GetString("unichan_auth_token", null);
            Assert.AreEqual(newToken, stored);
        }

        [Test]
        public void RegenerateToken_NewTokenValidatesCorrectly()
        {
            _manager.Initialize();
            _manager.RegenerateToken(8090);
            var newToken = _manager.GetToken();

            var result = _manager.ValidateToken($"Bearer {newToken}");

            Assert.IsTrue(result);
        }
    }
}
