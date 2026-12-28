using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // While its window is in the back, Unity leaves EditorApplication.delayCall alone. What
    // a request has put off runs all the same - that, and nothing else.
    public sealed class DelayedCallsTests
    {
        private EditorApplication.CallbackFunction _aside;
        private List<string> _ran;

        [SetUp]
        public void SetAside()
        {
            _aside = EditorApplication.delayCall;
            EditorApplication.delayCall = null;
            _ran = new List<string>();
        }

        [TearDown]
        public void PutBack() => EditorApplication.delayCall = _aside;

        private void PutOff(string name, Action then = null)
        {
            EditorApplication.delayCall += () =>
            {
                _ran.Add(name);
                if (then != null) then();
            };
        }

        [Test]
        public void WhatARequestPutsOffRunsAfterAMoment()
        {
            PutOff("before the request");
            DelayedCalls.Begin();
            PutOff("first", () => PutOff("second"));
            DelayedCalls.Tick(100);
            DelayedCalls.Tick(100 + DelayedCalls.Patience / 2);
            Assert.That(_ran, Is.Empty, "Unity itself comes first");
            DelayedCalls.End();
            DelayedCalls.Tick(101);
            Assert.That(_ran, Is.EqualTo(new[] { "first" }));
            DelayedCalls.Tick(102);
            DelayedCalls.Tick(103);
            Assert.That(_ran, Is.EqualTo(new[] { "first", "second" }), "also what that has put off in turn");

            DelayedCalls.Tick(104);
            PutOff("after the request");
            DelayedCalls.Tick(105);
            DelayedCalls.Tick(106);
            Assert.That(_ran, Has.Count.EqualTo(2));
            Assert.That(EditorApplication.delayCall.GetInvocationList(), Has.Length.EqualTo(2), "the others are left to Unity");
        }

        [Test]
        public void WhatUnityHasCalledDoesNotRunTwice()
        {
            DelayedCalls.Begin();
            PutOff("once");
            DelayedCalls.Tick(100);
            EditorApplication.CallbackFunction unity = EditorApplication.delayCall;
            EditorApplication.delayCall = null;
            unity();
            DelayedCalls.End();
            DelayedCalls.Tick(101);
            DelayedCalls.Tick(102);
            Assert.That(_ran, Is.EqualTo(new[] { "once" }));
        }

        [Test]
        public void OneThatLetsTheEditorGoOnDoesNotHaveTheNextRunTwice()
        {
            DelayedCalls.Begin();
            PutOff("first", () => { DelayedCalls.Tick(200); DelayedCalls.Tick(201); });
            PutOff("second");
            DelayedCalls.End();
            DelayedCalls.Tick(100);
            DelayedCalls.Tick(101);
            Assert.That(_ran, Is.EqualTo(new[] { "first", "second" }));
        }

        [Test]
        public void OneThatFailsDoesNotStopTheNext()
        {
            DelayedCalls.Begin();
            EditorApplication.delayCall += () => { throw new InvalidOperationException("on purpose"); };
            PutOff("next");
            DelayedCalls.End();
            DelayedCalls.Tick(100);
            Debug.unityLogger.logEnabled = false;
            try { DelayedCalls.Tick(101); }
            finally { Debug.unityLogger.logEnabled = true; }
            DelayedCalls.Tick(102);
            Assert.That(_ran, Is.EqualTo(new[] { "next" }));
            Assert.That(EditorApplication.delayCall, Is.Null);
        }
    }
}
