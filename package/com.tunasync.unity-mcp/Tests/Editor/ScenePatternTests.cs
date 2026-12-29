using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class ScenePatternTests
    {
        [Test]
        public void CancelledQueryStopsInsteadOfReturningResults()
        {
            var root = new GameObject("McpSearchHat");
            try
            {
                var ctx = new RequestContext("test", "cancel", new CancellationToken(true), null);
                var args = new JObject { ["query"] = "SearchHat" };
                Assert.Throws<System.OperationCanceledException>(() => StateHandlers.SceneQuery(args, ctx));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void TimeoutOnAChildDoesNotReturnTheEarlierMatch()
        {
            var root = new GameObject("McpSearch" + new string('a', 10) + "b");
            try
            {
                var ctx = new RequestContext("test", "timeout", CancellationToken.None, null);
                var args = new JObject { ["query"] = "McpSearch*a*a*a*a*a*a*a*a*a*ab" };
                var result = (JObject)StateHandlers.SceneQuery(args, ctx).GetAwaiter().GetResult();
                Assert.AreEqual(1, (int)result["total"]);

                new GameObject("McpSearch" + new string('a', 64)).transform.SetParent(root.transform);
                var error = Assert.Throws<McpHandlerException>(() => StateHandlers.SceneQuery(args, ctx));
                Assert.AreEqual(ErrorCodes.InvalidParams, error.Error.Code);
                StringAssert.Contains("fewer *", error.Message);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
