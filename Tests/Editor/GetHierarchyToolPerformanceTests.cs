using System.Diagnostics;
using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Unichan.Editor.Tools;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unichan.Editor.Tests
{
    /// <summary>
    /// Performance tests for GetHierarchyTool.
    /// Verifies that ExecuteAsync completes within an acceptable time budget
    /// across three representative scene structures with 10,000+ GameObjects.
    ///
    /// Threshold: 5,000ms (conservative; adjust after profiling on target hardware).
    /// </summary>
    [TestFixture]
    internal sealed class GetHierarchyToolPerformanceTests
    {
        /// <summary>
        /// Accepted upper bound for a single ExecuteAsync call in milliseconds.
        /// Set conservatively to allow adjustment after real-world profiling.
        /// </summary>
        private const long ThresholdMs = 5000L;

        private GetHierarchyTool _tool;

        [SetUp]
        public void SetUp()
        {
            _tool = new GetHierarchyTool();
            CleanScene();
        }

        [TearDown]
        public void TearDown()
        {
            CleanScene();
        }

        // -----------------------------------------------------------------------
        // Flat: 10,000 root GameObjects, no children
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_Flat10000_Run1_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateFlat(10000);
            Assert.AreEqual(10000, BenchmarkSceneGenerator.CountAllGameObjects());

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Flat 10,000] Run 1: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        [Test]
        public void ExecuteAsync_Flat10000_Run2_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateFlat(10000);

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Flat 10,000] Run 2: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        [Test]
        public void ExecuteAsync_Flat10000_Run3_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateFlat(10000);

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Flat 10,000] Run 3: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        // -----------------------------------------------------------------------
        // Nested (wide): 100 roots x 100 children = 10,100 GameObjects
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_Nested100x100_Run1_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateNested(100, 100);
            // 100 roots + 100*100 children = 10,100 total
            Assert.AreEqual(10100, BenchmarkSceneGenerator.CountAllGameObjects());

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Nested 100x100] Run 1: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        [Test]
        public void ExecuteAsync_Nested100x100_Run2_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateNested(100, 100);

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Nested 100x100] Run 2: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        [Test]
        public void ExecuteAsync_Nested100x100_Run3_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateNested(100, 100);

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Nested 100x100] Run 3: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        // -----------------------------------------------------------------------
        // Deep: 10 roots x 10 children x 100 grandchildren = 10,110 GameObjects
        // -----------------------------------------------------------------------

        [Test]
        public void ExecuteAsync_Deep10x10x100_Run1_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateDeep(10, 10, 100);
            // 10 roots + 10*10 children + 10*10*100 grandchildren = 10 + 100 + 10,000 = 10,110 total
            Assert.AreEqual(10110, BenchmarkSceneGenerator.CountAllGameObjects());

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Deep 10x10x100] Run 1: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        [Test]
        public void ExecuteAsync_Deep10x10x100_Run2_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateDeep(10, 10, 100);

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Deep 10x10x100] Run 2: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        [Test]
        public void ExecuteAsync_Deep10x10x100_Run3_CompletesWithinThreshold()
        {
            BenchmarkSceneGenerator.GenerateDeep(10, 10, 100);

            var elapsed = MeasureExecuteAsync();

            Assert.LessOrEqual(elapsed, ThresholdMs,
                $"[Deep 10x10x100] Run 3: {elapsed}ms exceeded threshold {ThresholdMs}ms");
        }

        // -----------------------------------------------------------------------
        // GO count verification tests (isolated, no performance assertion)
        // -----------------------------------------------------------------------

        [Test]
        public void GenerateFlat_10000_ProducesCorrectCount()
        {
            BenchmarkSceneGenerator.GenerateFlat(10000);
            Assert.AreEqual(10000, BenchmarkSceneGenerator.CountAllGameObjects());
        }

        [Test]
        public void GenerateNested_100x100_ProducesCorrectCount()
        {
            BenchmarkSceneGenerator.GenerateNested(100, 100);
            Assert.AreEqual(10100, BenchmarkSceneGenerator.CountAllGameObjects());
        }

        [Test]
        public void GenerateDeep_10x10x100_ProducesCorrectCount()
        {
            BenchmarkSceneGenerator.GenerateDeep(10, 10, 100);
            // 10 roots + 100 children + 10,000 grandchildren = 10,110
            Assert.AreEqual(10110, BenchmarkSceneGenerator.CountAllGameObjects());
        }

        // -----------------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------------

        private long MeasureExecuteAsync()
        {
            var sw = Stopwatch.StartNew();
            _tool.ExecuteAsync(new JObject(), CancellationToken.None).Wait();
            sw.Stop();
            return sw.ElapsedMilliseconds;
        }

        private static void CleanScene()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var go in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
