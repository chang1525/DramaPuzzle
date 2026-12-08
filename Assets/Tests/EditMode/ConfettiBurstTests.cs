using System.IO;
using DramaPuzzle.Core.Json;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Core.Session;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    /// <summary>§8.5.1 pháo sau lưng: model C# phải ra đúng keyframe Figma Feel 01 (fingerprint đọc từ Figma 08/12/2026).</summary>
    public class ConfettiBurstTests
    {
        const string FixturePath = "Assets/Tests/EditMode/Fixtures/figma_burst_fingerprint.json";
        static readonly string[] Fields = { "OPACITY", "TRANSLATION_X", "TRANSLATION_Y", "ROTATION", "SCALE_XY" };

        static string Hex(double[] c) => $"{(int)System.Math.Round(c[0] * 255):x2}{(int)System.Math.Round(c[1] * 255):x2}{(int)System.Math.Round(c[2] * 255):x2}";

        [Test]
        public void Burst_MatchesFigmaFeel01_AllPieces()
        {
            var root = JsonReader.Parse(File.ReadAllText(FixturePath));
            var boxes = root.Get("boxes").Items;
            var cfgs = new[] { ConfettiBurst.Normal1, ConfettiBurst.Normal2, ConfettiBurst.Combo };
            int k = 0;
            for (int p = 0; p < 3; p++)
            {
                var pieces = ConfettiBurst.Generate(cfgs[p], boxes[p].Items[0].AsNumber, boxes[p].Items[1].AsNumber);
                foreach (var piece in pieces)
                {
                    Check(piece, piece.Back, root.Get("backs").Items[k], $"back #{k}");
                    Check(piece, piece.Front, root.Get("fronts").Items[k], $"front #{k}");
                    k++;
                }
            }
            Assert.AreEqual(52, k);
        }

        static void Check(BurstPiece piece, MotionLayer l, JsonNode fp, string tag)
        {
            var it = fp.Items;
            Assert.AreEqual(it[0].AsString, piece.Shape == BurstShape.Rect ? "R" : piece.Shape == BurstShape.Star ? "S" : "E", tag);
            Assert.AreEqual(it[1].AsNumber, piece.Rot0, 0.002, tag + " rot0");
            Assert.AreEqual(it[2].AsNumber, piece.W, 0.01, tag + " w");
            Assert.AreEqual(it[3].AsNumber, piece.H, 0.01, tag + " h");
            Assert.AreEqual(it[4].AsNumber, piece.StrokeWeight, 0.001, tag + " stroke");
            Assert.AreEqual(it[5].AsNumber, piece.Radius, 0.001, tag + " radius");
            Assert.AreEqual(it[6].AsString, Hex(piece.Fill), tag + " fill");
            Assert.AreEqual(it[7].AsString, Hex(piece.Stroke), tag + " strokeColor");
            var tracks = it[8].Items;
            for (int f = 0; f < Fields.Length; f++)
            {
                var tr = l.Track(Fields[f]);
                var e = tracks[f].Items;
                string ft = $"{tag} {Fields[f]}";
                Assert.AreEqual((int)e[0].AsNumber, tr.Count, ft + " count");
                Assert.AreEqual(e[1].AsNumber, tr.StartTime, 0.002, ft + " t0");
                Assert.AreEqual(e[2].AsNumber, tr.EndTime, 0.002, ft + " tN");
                Assert.AreEqual(e[3].AsNumber, tr.LastValue, 0.011, ft + " vN");
                double sv = 0, st = 0;
                for (int i = 0; i < tr.Count; i++) { sv += tr.ValueAt(i); st += tr.TimeAt(i); }
                Assert.AreEqual(e[4].AsNumber, sv, 0.011 * tr.Count, ft + " sumV");
                Assert.AreEqual(e[5].AsNumber, st, 0.002 * tr.Count, ft + " sumT");
            }
        }

        [Test]
        public void Combo_WindowSevenSeconds_BreaksOnTimeoutAndBreak()
        {
            var c = new ComboCounter();
            Assert.AreEqual(1, c.RegisterCorrect());
            c.Tick(6.9);
            Assert.AreEqual(2, c.RegisterCorrect());
            c.Tick(7.0);
            Assert.AreEqual(3, c.RegisterCorrect());
            Assert.AreEqual(4, c.RegisterCorrect());
            c.Tick(7.01);
            Assert.AreEqual(0, c.Count);
            Assert.AreEqual(1, c.RegisterCorrect());
            c.Break();
            Assert.AreEqual(1, c.RegisterCorrect());
            Assert.AreSame(ConfettiBurst.Combo, ConfettiBurst.ForCombo(5));
            Assert.AreSame(ConfettiBurst.Normal2, ConfettiBurst.ForCombo(2));
            Assert.AreSame(ConfettiBurst.Normal1, ConfettiBurst.ForCombo(1));
        }
    }
}
