// Shim mínimo da UnityEngine para rodar os testes EditMode fora da Unity.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
    public static class Application
    {
        public static string dataPath => Path.Combine(Environment.GetEnvironmentVariable("ARENA_ROOT") ?? Directory.GetCurrentDirectory(), "Assets");
    }
    public static class JsonUtility
    {
        public static T FromJson<T>(string json)
        {
            var o = JsonConvert.DeserializeObject<T>(json, new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Ignore });
            Fill(o, 0);
            return o;
        }
        // A Unity nunca deixa array/lista/classe [Serializable] nula depois de desserializar.
        static void Fill(object o, int depth)
        {
            if (o == null || depth > 8) return;
            foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var t = f.FieldType; var v = f.GetValue(o);
                if (v == null)
                {
                    if (t.IsArray) v = Array.CreateInstance(t.GetElementType(), 0);
                    else if (t == typeof(string)) v = "";
                    else if (t.IsClass && t.GetCustomAttribute<SerializableAttribute>() != null && t.GetConstructor(Type.EmptyTypes) != null) v = Activator.CreateInstance(t);
                    if (v != null) f.SetValue(o, v);
                }
                if (v is Array arr) { if (!t.GetElementType().IsPrimitive) foreach (var e in arr) Fill(e, depth + 1); }
                else if (v != null && t.IsClass && t != typeof(string)) Fill(v, depth + 1);
            }
        }
    }
}
namespace UnityEngine
{
    public struct Color { public float r, g, b, a; }
    public static class ColorUtility
    {
        // Mesmo formato aceito pela Unity: #RGB, #RRGGBB, #RGBA, #RRGGBBAA ou nome de cor simples.
        static readonly string[] Names = { "red","cyan","blue","darkblue","lightblue","purple","yellow","lime","fuchsia","white","silver","grey","gray","black","orange","brown","maroon","green","olive","navy","teal","aqua","magenta" };
        public static bool TryParseHtmlString(string s, out Color c)
        {
            c = default;
            if (string.IsNullOrEmpty(s)) return false;
            if (s[0] != '#') return System.Array.IndexOf(Names, s.ToLowerInvariant()) >= 0;
            string h = s.Substring(1);
            if (h.Length != 3 && h.Length != 4 && h.Length != 6 && h.Length != 8) return false;
            foreach (char ch in h) if (!System.Uri.IsHexDigit(ch)) return false;
            return true;
        }
    }
}
