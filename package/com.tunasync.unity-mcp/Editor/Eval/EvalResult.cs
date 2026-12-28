// What a snippet returned, as JSON.
// A lazy query (Where, Select, yield) runs only while it is written down. So
// this is part of the snippet's run: on the main thread, with its logs still
// collected, and what throws here is the snippet's error.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using EditorBrowsableAttribute = System.ComponentModel.EditorBrowsableAttribute;
using EditorBrowsableState = System.ComponentModel.EditorBrowsableState;

namespace TunaSync.UnityMCP.Editor
{
    internal sealed class EvalResult
    {
        public const int MaxChars = 256 * 1024;
        internal const int PreviewChars = 10000;
        internal const int MaxLevels = 200;
        private const int MaxErrors = 10;
        private const int MaxDataChars = 20000;

        private static readonly IContractResolver Contracts = new ResultContracts();

        /// <summary>In every Unity object, and nothing that a caller asks for.</summary>
        private static readonly string[] Bookkeeping =
        {
            "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset",
            "m_GameObject", "m_EditorHideFlags", "m_EditorClassIdentifier", "m_Script", "m_Name", "serializedVersion",
        };

        private readonly StringBuilder _json = new StringBuilder(1024);
        private readonly List<string> _errors = new List<string>();
        private int _moreErrors;

        public bool Truncated { get; private set; }

        /// <summary>JSON text; only the beginning of it when Truncated.</summary>
        public string Json => _json.ToString();

        /// <summary>What could not be read and is missing, as "where: why"; null when nothing is.</summary>
        public string[] Errors
        {
            get
            {
                if (_errors.Count == 0) return null;
                List<string> all = new List<string>(_errors);
                if (_moreErrors > 0) all.Add("and " + _moreErrors + " more");
                return all.ToArray();
            }
        }

        /// <summary>MAIN THREAD ONLY. Throws what the result itself throws, e.g. a query that fails midway.</summary>
        public static EvalResult Of(object value, int maxChars = MaxChars)
        {
            EvalResult result = new EvalResult();
            JsonSerializer serializer = JsonSerializer.Create(new JsonSerializerSettings
            {
                ContractResolver = Contracts,
                NullValueHandling = NullValueHandling.Ignore,
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                Formatting = Formatting.None,
                Converters = new JsonConverter[] { new UnityObjects(), new ObjectKeys(), new Tasks() },
                Error = result.OnError,
            });
            try
            {
                LimitedWriter writer = new LimitedWriter(new CappedText(result._json, maxChars));
                serializer.Serialize(writer, value);
                writer.Flush();
            }
            catch (TooLongException)
            {
                result.Truncated = true;
                result._json.Length = Math.Min(result._json.Length, maxChars);
            }
            return result;
        }

        /// <summary>For the answer. Not read back into tokens: that would rewrite every text that looks like a date.</summary>
        public JToken ToToken()
        {
            if (!Truncated) return new JRaw(Json);
            return new JObject
            {
                ["truncated"] = true,
                ["preview"] = _json.ToString(0, Math.Min(PreviewChars, _json.Length)),
                ["note"] = "longer than " + MaxChars + " characters: return less of it, or write it to a file",
            };
        }

        /// <summary>
        /// A part that throws is left out and named. The result itself, and a text
        /// that has become too long, end it: nobody is current then, or nothing helps.
        /// </summary>
        private void OnError(object sender, Newtonsoft.Json.Serialization.ErrorEventArgs e)
        {
            ErrorContext context = e.ErrorContext;
            if (context.Error is TooLongException || e.CurrentObject == null) return;
            context.Handled = true;
            if (_errors.Count >= MaxErrors)
            {
                _moreErrors++;
                return;
            }
            Exception cause = context.Error.GetBaseException();
            string member = context.Member is string ? "." + context.Member : "[" + context.Member + "]";
            // The path has the member already when it was half written.
            string where = ("." + context.Path).EndsWith(member, StringComparison.Ordinal)
                ? context.Path
                : (context.Path + member).TrimStart('.');
            _errors.Add(where + ": " + cause.GetType().Name + ": " + cause.Message);
        }

        // ---- tasks ----------------------------------------------------------

        /// <summary>The value as a task, when it is one (Task, Task of T, ValueTask).</summary>
        internal static Task AsTask(object value)
        {
            if (value == null) return null;
            return value as Task ??
                (IsValueTask(value.GetType()) ? (Task)value.GetType().GetMethod("AsTask").Invoke(value, null) : null);
        }

        private static bool IsValueTask(Type type)
        {
            return type.IsValueType && type.Namespace == "System.Threading.Tasks" &&
                   type.Name.StartsWith("ValueTask", StringComparison.Ordinal);
        }

        /// <summary>What a task that ran to its end has returned.</summary>
        internal static object ResultOf(Task done)
        {
            PropertyInfo result = done.GetType().GetProperty("Result");
            return result == null || result.PropertyType.Name == "VoidTaskResult" ? null : result.GetValue(done, null);
        }

        // ---- Unity objects --------------------------------------------------

        /// <summary>What it is and where to find it.</summary>
        internal static JObject Describe(UnityEngine.Object o, bool withData)
        {
            Type type = o.GetType();
            JObject described = new JObject
            {
                ["type"] = type.Namespace == "UnityEngine" || type.Namespace == "UnityEditor" ? type.Name : type.FullName,
                ["name"] = o.name,
                ["instanceId"] = o.GetInstanceID(),
            };
            GameObject go = o as GameObject;
            Component component = o as Component;
            if (EditorUtility.IsPersistent(o)) described["assetPath"] = AssetDatabase.GetAssetPath(o);
            if (go != null || component != null)
            {
                described["path"] = HandlerUtil.GetHierarchyPath(go != null ? go.transform : component.transform);
            }
            if (go != null)
            {
                described["activeInHierarchy"] = go.activeInHierarchy;
                described["components"] = new JArray(HandlerUtil.ComponentShortNames(go));
            }
            if (withData && (component != null || o is ScriptableObject || o is Material || o is AssetImporter))
            {
                AddData(described, o);
            }
            return described;
        }

        /// <summary>The fields that are saved with it, as the Inspector shows them.</summary>
        private static void AddData(JObject described, UnityEngine.Object o)
        {
            try
            {
                string json = EditorJsonUtility.ToJson(o);
                if (json.Length > MaxDataChars)
                {
                    described["data"] = "(" + json.Length + " characters: return the fields you need)";
                    return;
                }
                foreach (JProperty only in Protocol.Deserialize<JObject>(json).Properties()) // {"Light":{...}}
                {
                    JObject fields = only.Value as JObject;
                    if (fields == null) continue;
                    foreach (string name in Bookkeeping) fields.Remove(name);
                    described["data"] = fields;
                    return;
                }
            }
            catch (Exception) { } // not every object can be written down, and nan is not JSON
        }

        // ---- how values are written ------------------------------------------

        private sealed class ResultContracts : DefaultContractResolver
        {
            public ResultContracts()
            {
                NamingStrategy = new CamelCaseNamingStrategy();
            }

            protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization serialization)
            {
                JsonProperty property = base.CreateProperty(member, serialization);
                // Color.linear is a Color that has a .linear, and Matrix4x4.inverse a matrix with
                // an .inverse: one colour in a result filled all of the 256 KB. Hidden from code
                // completion are the hundreds of ways to swap the x, y, z of a Unity.Mathematics vector.
                bool ownType = member.DeclaringType.IsValueType && property.PropertyType == member.DeclaringType;
                EditorBrowsableAttribute shown = member.GetCustomAttribute<EditorBrowsableAttribute>();
                if (ownType || (shown != null && shown.State == EditorBrowsableState.Never)) property.Ignored = true;
                return property;
            }
        }

        private abstract class OneWay : JsonConverter
        {
            public override bool CanRead => false;

            public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer)
                => throw new NotSupportedException();
        }

        /// <summary>
        /// Their properties are not read: .mesh and .material put a copy into the
        /// scene, others throw, and nobody wants to read a whole mesh.
        /// </summary>
        private sealed class UnityObjects : OneWay
        {
            public override bool CanConvert(Type type) => typeof(UnityEngine.Object).IsAssignableFrom(type);

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                UnityEngine.Object o = (UnityEngine.Object)value;
                if (o == null) writer.WriteNull(); // missing or destroyed; for C# it is not null
                else Describe(o, writer.WriteState == WriteState.Start).WriteTo(writer);
            }
        }

        /// <summary>
        /// Dictionaries with objects as keys. Two materials can have the same name,
        /// and vectors are written with two decimals: the second one would replace the first.
        /// </summary>
        private sealed class ObjectKeys : OneWay
        {
            public override bool CanConvert(Type type)
            {
                if (!typeof(IDictionary).IsAssignableFrom(type)) return false;
                foreach (Type i in type.GetInterfaces())
                {
                    if (!i.IsGenericType || i.GetGenericTypeDefinition() != typeof(IDictionary<,>)) continue;
                    Type key = i.GetGenericArguments()[0];
                    return !key.IsEnum && (key.Namespace != "System" || key.IsGenericType || key == typeof(object));
                }
                return true;
            }

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                Dictionary<string, object> named = new Dictionary<string, object>();
                Dictionary<string, int> used = new Dictionary<string, int>();
                foreach (DictionaryEntry entry in (IDictionary)value)
                {
                    string text = Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? "";
                    int n;
                    used.TryGetValue(text, out n);
                    string name;
                    do { name = ++n == 1 ? text : text + " #" + n; } while (named.ContainsKey(name));
                    used[text] = n;
                    named[name] = entry.Value;
                }
                serializer.Serialize(writer, named);
            }
        }

        /// <summary>
        /// A task inside a result. To read the .Result of one that still runs blocks
        /// the main thread, which that task mostly needs to get on: Unity never came back.
        /// </summary>
        private sealed class Tasks : OneWay
        {
            public override bool CanConvert(Type type) => typeof(Task).IsAssignableFrom(type) || IsValueTask(type);

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                Task task = AsTask(value);
                Dictionary<string, object> state = new Dictionary<string, object> { ["task"] = task.Status.ToString() };
                if (task.Status == TaskStatus.RanToCompletion) state["result"] = ResultOf(task);
                if (task.Exception != null) state["error"] = task.Exception.GetBaseException().Message;
                serializer.Serialize(writer, state);
            }
        }

        // ---- limits ---------------------------------------------------------

        private sealed class TooLongException : Exception { }

        private sealed class CappedText : StringWriter
        {
            private readonly int _cap;

            public CappedText(StringBuilder text, int cap) : base(text, CultureInfo.InvariantCulture)
            {
                _cap = cap;
            }

            private void Check()
            {
                if (GetStringBuilder().Length > _cap) throw new TooLongException();
            }

            public override void Write(char value)
            {
                base.Write(value);
                Check();
            }

            public override void Write(string value)
            {
                base.Write(value);
                Check();
            }

            public override void Write(char[] buffer, int index, int count)
            {
                base.Write(buffer, index, count);
                Check();
            }
        }

        /// <summary>
        /// Objects within objects without end would overflow the stack, and that ends Unity.
        /// A JRaw or a comment of the snippet goes out unread: what is not JSON would
        /// break the whole frame, and with it the connection.
        /// </summary>
        private sealed class LimitedWriter : JsonTextWriter
        {
            public LimitedWriter(TextWriter text) : base(text) { }

            public override void WriteRawValue(string json)
            {
                JToken token = JValue.CreateNull();
                if (!string.IsNullOrWhiteSpace(json))
                {
                    try
                    {
                        using (JsonTextReader reader = new JsonTextReader(new StringReader(json)))
                        {
                            reader.DateParseHandling = DateParseHandling.None;
                            reader.MaxDepth = null;
                            token = JToken.ReadFrom(reader, new JsonLoadSettings());
                            while (reader.Read()) { } // more than one value is no JSON either
                        }
                    }
                    catch (JsonException) { token = new JValue(json); }
                }
                token.WriteTo(this);
            }

            // undefined and new Date(1) are JavaScript, not JSON.
            public override void WriteUndefined()
            {
                WriteNull();
            }

            public override void WriteStartConstructor(string name)
            {
                WriteStartArray();
                WriteValue("new " + name);
            }

            public override void WriteEndConstructor()
            {
                WriteEndArray();
            }

            public override void WriteComment(string text)
            {
                if (WriteState != WriteState.Array) WriteNull(); // it stands where a value has to be
            }

            public override void WriteStartObject()
            {
                Check();
                base.WriteStartObject();
            }

            public override void WriteStartArray()
            {
                Check();
                base.WriteStartArray();
            }

            private void Check()
            {
                if (Top >= MaxLevels) throw new JsonWriterException("more than " + MaxLevels + " levels deep");
            }
        }
    }
}
