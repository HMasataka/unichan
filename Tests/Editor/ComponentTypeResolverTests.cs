using System;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEngine;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class ComponentTypeResolverTests
    {
        // -------------------------------------------------------------------
        // ResolveType: Fully-qualified name resolution
        // -------------------------------------------------------------------

        [Test]
        public void ResolveType_FullyQualifiedName_ReturnsRigidbody()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("UnityEngine.Rigidbody");

            Assert.IsNull(error);
            Assert.AreEqual(typeof(Rigidbody), type);
        }

        [Test]
        public void ResolveType_FullyQualifiedName_ReturnsBoxCollider()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("UnityEngine.BoxCollider");

            Assert.IsNull(error);
            Assert.AreEqual(typeof(BoxCollider), type);
        }

        // -------------------------------------------------------------------
        // ResolveType: Short name resolution
        // -------------------------------------------------------------------

        [Test]
        public void ResolveType_ShortName_ReturnsRigidbody()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("Rigidbody");

            Assert.IsNull(error);
            Assert.AreEqual(typeof(Rigidbody), type);
        }

        [Test]
        public void ResolveType_ShortName_ReturnsBoxCollider()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("BoxCollider");

            Assert.IsNull(error);
            Assert.AreEqual(typeof(BoxCollider), type);
        }

        [Test]
        public void ResolveType_ShortName_ReturnsMeshRenderer()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("MeshRenderer");

            Assert.IsNull(error);
            Assert.AreEqual(typeof(MeshRenderer), type);
        }

        // -------------------------------------------------------------------
        // ResolveType: Typo suggestions
        // -------------------------------------------------------------------

        [Test]
        public void ResolveType_Typo_ReturnsSuggestion()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("Rigibody");

            Assert.IsNull(type);
            Assert.IsNotNull(error);
            StringAssert.Contains("Rigidbody", error);
            StringAssert.Contains("Did you mean", error);
        }

        [Test]
        public void ResolveType_Typo_BoxColider_ReturnsSuggestion()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("BoxColider");

            Assert.IsNull(type);
            Assert.IsNotNull(error);
            StringAssert.Contains("BoxCollider", error);
        }

        // -------------------------------------------------------------------
        // ResolveType: Unknown type with no close match
        // -------------------------------------------------------------------

        [Test]
        public void ResolveType_CompletelyUnknown_ReturnsError()
        {
            var (type, error) = ComponentTypeResolver.ResolveType("XyzAbcDefGhiJklMno");

            Assert.IsNull(type);
            Assert.IsNotNull(error);
            StringAssert.Contains("Unknown component type", error);
        }

        // -------------------------------------------------------------------
        // Resolve (JObject overload): parameter extraction
        // -------------------------------------------------------------------

        [Test]
        public void Resolve_ValidParameter_ReturnsType()
        {
            var args = new JObject { ["componentType"] = "Rigidbody" };

            var (type, error) = ComponentTypeResolver.Resolve(args);

            Assert.IsNull(error);
            Assert.AreEqual(typeof(Rigidbody), type);
        }

        [Test]
        public void Resolve_MissingParameter_ReturnsError()
        {
            var args = new JObject();

            var (type, error) = ComponentTypeResolver.Resolve(args);

            Assert.IsNull(type);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }

        [Test]
        public void Resolve_NullArguments_ReturnsError()
        {
            var (type, error) = ComponentTypeResolver.Resolve(null);

            Assert.IsNull(type);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }

        [Test]
        public void Resolve_EmptyTypeName_ReturnsError()
        {
            var args = new JObject { ["componentType"] = "" };

            var (type, error) = ComponentTypeResolver.Resolve(args);

            Assert.IsNull(type);
            Assert.IsNotNull(error);
            Assert.IsTrue(error.IsError);
        }

        [Test]
        public void Resolve_CustomParamName_ReturnsType()
        {
            var args = new JObject { ["myType"] = "Rigidbody" };

            var (type, error) = ComponentTypeResolver.Resolve(args, "myType");

            Assert.IsNull(error);
            Assert.AreEqual(typeof(Rigidbody), type);
        }

        // -------------------------------------------------------------------
        // LevenshteinDistance: unit tests
        // -------------------------------------------------------------------

        [Test]
        public void LevenshteinDistance_SameStrings_ReturnsZero()
        {
            Assert.AreEqual(0, ComponentTypeResolver.LevenshteinDistance("abc", "abc"));
        }

        [Test]
        public void LevenshteinDistance_EmptyAndNonEmpty_ReturnsLength()
        {
            Assert.AreEqual(3, ComponentTypeResolver.LevenshteinDistance("", "abc"));
            Assert.AreEqual(3, ComponentTypeResolver.LevenshteinDistance("abc", ""));
        }

        [Test]
        public void LevenshteinDistance_SingleDeletion_ReturnsOne()
        {
            Assert.AreEqual(1, ComponentTypeResolver.LevenshteinDistance("abc", "ab"));
        }

        [Test]
        public void LevenshteinDistance_SingleInsertion_ReturnsOne()
        {
            Assert.AreEqual(1, ComponentTypeResolver.LevenshteinDistance("ab", "abc"));
        }

        [Test]
        public void LevenshteinDistance_SingleSubstitution_ReturnsOne()
        {
            Assert.AreEqual(1, ComponentTypeResolver.LevenshteinDistance("abc", "axc"));
        }

        [Test]
        public void LevenshteinDistance_Rigibody_Rigidbody_ReturnsOne()
        {
            // Missing 'd' in Rigidbody
            Assert.AreEqual(1, ComponentTypeResolver.LevenshteinDistance("Rigibody", "Rigidbody"));
        }
    }
}
