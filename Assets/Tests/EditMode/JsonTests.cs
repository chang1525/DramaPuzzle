using DramaPuzzle.Core.Json;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class JsonTests
    {
        [Test]
        public void Parse_L001_ReadsHookAndCharacters()
        {
            var root = JsonReader.Parse(TestFixtures.L001);
            Assert.AreEqual("L001", root.Get("level").Get("id").AsString);
            Assert.AreEqual(4, root.Get("characters").Items.Count);
            Assert.AreEqual(888.632, root.Get("characters").Items[1].Get("correctPosition").Get("x").AsNumber, 1e-9);
        }

        [Test]
        public void Parse_HandlesBomEscapesUnicode()
        {
            var root = JsonReader.Parse("﻿{\"a\":\"x\\\"y\u2019\",\"b\":null,\"c\":[1,-2.5e2,true]}");
            Assert.AreEqual("x\"y’", root.Get("a").AsString);
            Assert.AreEqual(JsonKind.Null, root.Get("b").Kind);
            Assert.AreEqual(-250.0, root.Get("c").Items[1].AsNumber);
            Assert.IsTrue(root.Get("c").Items[2].AsBool);
            Assert.IsNull(root.Get("missing"));
            Assert.IsFalse(root.Has("missing"));
        }

        [Test]
        public void Parse_Invalid_ThrowsWithLine()
        {
            var ex = Assert.Throws<JsonFormatException>(() => JsonReader.Parse("{\n \"a\": }"));
            Assert.AreEqual(2, ex.Line);
        }

        [Test]
        public void Write_RoundTrip_KeepsOrderAndNumbers()
        {
            var first = JsonReader.Parse(TestFixtures.L002);
            var text = JsonWriter.Write(first);
            var second = JsonReader.Parse(text);
            Assert.AreEqual(JsonWriter.Write(first, false), JsonWriter.Write(second, false));
            StringAssert.Contains("\"x\": 770", text);
            Assert.AreEqual("schemaVersion", second.Members[0].Key);
        }
    }
}
