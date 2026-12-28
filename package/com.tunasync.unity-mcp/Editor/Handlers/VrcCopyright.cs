// VRChat's copyright agreement (VRCCopyrightAgreement, SDK 3.8.1+).
//
// The SDK asks for it in a window, once for each content after every start of Unity -
// also for an update of content whose agreement VRChat has on record since long ago.
// Nobody may be there to answer. So whoever switches on approval in the chat reads
// VRChat's text there and accepts it for all they approve (UploadChat.Agreement), and
// for content with an agreement on record the SDK does not ask again. New content, and
// whatever VRChat has no agreement for, is still asked for by the SDK, and only a person
// answers that.
//
// By reflection, so it compiles in every project; without the SDK there is no question.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

namespace TunaSync.UnityMCP.Editor
{
    internal static class VrcCopyright
    {
        internal const string Question =
            "VRChat also asks a person at this PC for its copyright agreement: the upload waits for OK in the " +
            "VRChat SDK control panel";

        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static Type Sdk => HandlerUtil.FindType("VRC.SDKBase.VRCCopyrightAgreement");

        /// <summary>What a person certifies with OK, in VRChat's words. Null when this SDK does not ask.</summary>
        internal static string Text
        {
            get
            {
                try { return Sdk?.GetProperty("AgreementText", Static)?.GetValue(null) as string; }
                catch (Exception) { return null; }
            }
        }

        /// <summary>
        /// Whether the SDK will ask a person, as far as that can be told without asking
        /// VRChat. The ID is empty for new content.
        /// </summary>
        internal static bool WillAsk(string contentId, string accepted)
        {
            string text = Text;
            if (text == null) return false;
            return string.IsNullOrEmpty(contentId) || (!AnsweredThisSession(contentId) && accepted != text);
        }

        /// <summary>Whether VRChat has the signed-in user's agreement for this content on record.</summary>
        internal static async Task<bool> OnRecord(string contentId)
        {
            if (string.IsNullOrEmpty(contentId) || Sdk == null) return false;
            try
            {
                MethodInfo check = HandlerUtil.FindType("VRC.SDKBase.Editor.Api.VRCApi").GetMethod("CheckContentUploadConsent");
                object request = Activator.CreateInstance(check.GetParameters()[0].ParameterType);
                HandlerUtil.TrySetProp(request, "ContentId", contentId);
                HandlerUtil.TrySetProp(request, "AgreementCode", Sdk.GetField("AgreementCode", Static).GetRawConstantValue());
                HandlerUtil.TrySetProp(request, "Version", Sdk.GetField("Version", Static).GetRawConstantValue());
                Task answer = (Task)check.Invoke(null, new[] { request });
                await answer;
                object response = answer.GetType().GetProperty("Result").GetValue(answer);
                return Equals(HandlerUtil.GetFieldOrProp(response, "Agreed"), true);
            }
            catch (Exception) { return false; } // then the SDK asks
        }

        /// <summary>
        /// Right before the upload. Passes on what the person accepted when they switched
        /// on approval in the chat, if VRChat's text is still the same and VRChat has the
        /// agreement on record. True when the SDK will ask a person now.
        /// </summary>
        internal static bool AsksNow(string contentId, bool onRecord, string accepted)
        {
            string text = Text;
            if (text == null) return false;
            if (onRecord && accepted == text && !AnsweredThisSession(contentId))
            {
                try { Sdk.GetMethod("SaveContentAgreementToSession", Static)?.Invoke(null, new object[] { contentId }); }
                catch (Exception) { } // then the SDK asks
            }
            return !onRecord || !AnsweredThisSession(contentId);
        }

        private static bool AnsweredThisSession(string contentId)
        {
            try
            {
                List<string> answered = Sdk.GetProperty("AgreedContentThisSession", Static)?.GetValue(null) as List<string>;
                return answered != null && answered.Contains(contentId);
            }
            catch (Exception) { return false; }
        }
    }
}
