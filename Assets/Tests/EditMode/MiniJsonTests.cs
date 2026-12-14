using System.Collections.Generic;
using NUnit.Framework;
using Valkyria.Utils;

namespace Valkyria.Tests.EditMode
{
    public class MiniJsonTests
    {
        [Test]
        public void Deserialize_HandlesEmptyAndNull()
        {
            Assert.IsNull(MiniJson.Deserialize(null));
            Assert.IsNull(MiniJson.Deserialize(""));
        }

        [Test]
        public void Deserialize_ParsesNestedObjectsAndArrays()
        {
            const string json = "{\"heroId\":\"hero_irina\",\"level\":15,\"active\":true,\"tags\":[\"ssr\",\"dps\"]}";
            var root = MiniJson.Deserialize(json) as Dictionary<string, object>;

            Assert.IsNotNull(root);
            Assert.AreEqual("hero_irina", root["heroId"]);
            Assert.AreEqual(15L, root["level"]);
            Assert.AreEqual(true, root["active"]);

            var tags = root["tags"] as List<object>;
            Assert.IsNotNull(tags);
            Assert.AreEqual(2, tags.Count);
            Assert.AreEqual("ssr", tags[0]);
            Assert.AreEqual("dps", tags[1]);
        }
    }
}
