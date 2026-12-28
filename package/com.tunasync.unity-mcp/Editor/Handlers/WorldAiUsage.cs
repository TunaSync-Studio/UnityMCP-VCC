// VRChat's AI usage selection for worlds (SDK 3.10.7 and newer): any of the
// tags ai_assets / ai_code / ai_other, or ai_none alone, plus an optional text.
// VRChat asks for it before a world may be uploaded. The SDK panel enforces
// that; a scripted upload without it only logs a warning on 3.10.7 and fails
// from 3.11.0 on, so vrc.upload asks for it on every SDK that has the setting.
// It is the creator's own statement: nothing in here ever picks a value, and
// an update never changes what is saved with an existing world.
// https://creators.vrchat.com/worlds/ai-usage-disclosure/
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace TunaSync.UnityMCP.Editor
{
    internal sealed class WorldAiUsage
    {
        /// <summary>Same limit as the "AI Usage Details" field of the SDK panel.</summary>
        public const int MaxDetailsLength = 512;

        private const string None = "none";
        private const string TagPrefix = "ai_";
        private static readonly string[] Names = { "assets", "code", "other", None };

        private const string OldSdk =
            "the installed VRChat SDK has no AI usage setting (3.10.7 and newer do): " +
            "update the SDK, or leave ai_usage out";

        /// <summary>Chosen names in the panel's order, without duplicates.</summary>
        public readonly string[] Selected;
        /// <summary>Optional text shown on the world's page; null when not given.</summary>
        public readonly string Details;

        private WorldAiUsage(string[] selected, string details)
        {
            Selected = selected;
            Details = details;
        }

        /// <summary>The selection as VRCWorld.Tags entries.</summary>
        public List<string> Tags => Selected.Select(name => TagPrefix + name).ToList();

        /// <summary>
        /// {aiUsage?: string[], aiUsageDetails?: string} of a vrc.upload call,
        /// or null when neither was passed. Throws INVALID_PARAMS for anything
        /// VRChat would not accept.
        /// </summary>
        public static WorldAiUsage Read(JObject p, string target)
        {
            JToken usage = p != null ? p["aiUsage"] : null;
            JToken text = p != null ? p["aiUsageDetails"] : null;
            bool hasUsage = usage != null && usage.Type != JTokenType.Null;
            bool hasText = text != null && text.Type != JTokenType.Null;
            if (!hasUsage && !hasText) return null;

            if (target != "world")
                throw Invalid("ai_usage is for worlds only; VRChat does not ask for it on avatars");
            JArray list = usage as JArray;
            if (list == null || list.Count == 0)
                throw Invalid("ai_usage must list at least one of " + string.Join(", ", Names));
            foreach (JToken entry in list)
            {
                if (entry.Type != JTokenType.String || !Names.Contains(entry.Value<string>()))
                    throw Invalid("unknown ai_usage value " + entry + "; use " + string.Join(", ", Names));
            }

            HashSet<string> given = new HashSet<string>(list.Select(entry => entry.Value<string>()));
            string[] selected = Names.Where(given.Contains).ToArray();
            if (selected.Length > 1 && given.Contains(None))
                throw Invalid("ai_usage 'none' cannot be combined with other choices");

            string details = hasText ? text.ToString() : null;
            if (details != null && given.Contains(None))
                throw Invalid("ai_usage_details cannot be combined with ai_usage 'none'");
            if (details != null && details.Length > MaxDetailsLength)
                throw Invalid("ai_usage_details is longer than " + MaxDetailsLength + " characters");
            return new WorldAiUsage(selected, details);
        }

        /// <summary>Names of the AI usage tags among a world's tags, in the panel's order.</summary>
        public static string[] SavedIn(IEnumerable<string> tags)
        {
            HashSet<string> set = new HashSet<string>(tags ?? Enumerable.Empty<string>());
            return Names.Where(name => set.Contains(TagPrefix + name)).ToArray();
        }

        /// <summary>Why a new world must not be uploaded like this, or null.</summary>
        public static string NewWorldRefusal(bool sdkHasSetting, WorldAiUsage chosen)
        {
            if (!sdkHasSetting) return chosen != null ? OldSdk : null;
            if (chosen != null) return null;
            return "VRChat requires an AI usage choice before a world can be uploaded. Ask the " +
                "user which apply and pass them as ai_usage: assets (visuals or audio made with " +
                "generative AI), code (scripts or shaders written with AI help), other (any other " +
                "use, for example an AI agent working in the editor), or none (no generative AI " +
                "at all). Do not choose for the user. A server older than 2.7.0 has no ai_usage: " +
                "restarting the AI client updates it.";
        }

        /// <summary>
        /// Why an existing world must not be uploaded like this, or null. Its
        /// selection is saved on VRChat's side and is not sent with a build.
        /// </summary>
        public static string ExistingWorldRefusal(bool sdkHasSetting, IEnumerable<string> savedTags,
            string savedDetails, WorldAiUsage chosen)
        {
            if (!sdkHasSetting) return chosen != null ? OldSdk : null;

            const string panel = "in the VRChat SDK control panel (Builder > AI Usage, then Save Changes)";
            string[] saved = SavedIn(savedTags);
            if (saved.Length == 0)
            {
                return "this world has no saved AI usage yet, and VRChat requires one before an " +
                    "upload. An update never changes a world's saved details, so ask the user to " +
                    "set it once " + panel + ", then retry.";
            }
            if (saved.Length > 1 && saved.Contains(None))
            {
                return "this world's saved AI usage combines 'none' with other choices, which " +
                    "VRChat refuses. Ask the user to correct it " + panel + ", then retry.";
            }
            if (chosen != null &&
                (!chosen.Selected.SequenceEqual(saved) ||
                 chosen.Details != null && chosen.Details != (savedDetails ?? "")))
            {
                return "ai_usage differs from what is saved with this world (" +
                    string.Join(", ", saved) + "). An update never changes a world's saved " +
                    "details: ask the user to change it " + panel + ", or leave ai_usage out.";
            }
            return null;
        }

        private static McpHandlerException Invalid(string detail)
            => new McpHandlerException(ErrorCodes.InvalidParams, "vrc.upload: " + detail);
    }
}
