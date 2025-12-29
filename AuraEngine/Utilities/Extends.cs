using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace AuraEngine.Utilities
{
    public static partial class AlgorithmExtends
    {
#nullable enable
        /// <summary>
        /// Try to call the parameterless constructor of a type and get its instance. Get null if the type has no parameterless constructor.
        /// </summary>
        /// <typeparam name="T">The type of instance</typeparam>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException"></exception>
        public static T? TryCreateInstance<T>() where T : class
        {
            Type type = typeof(T);
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            var constructor = type.GetConstructor(Type.EmptyTypes);

            if (constructor != null)
            {
                return (T)constructor.Invoke(null);
            }

            return null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAsciiChar(this char src)
        {
            return (int)src <= 128;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string ReplaceIfEmpty(this string? str, string substitution)
        {
            if (str.IsNullOrEmpty()) return substitution;
            return str;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string TrimEnd(this string str, string suffix)
        {
            int i = str.Length, j = suffix.Length;
            if (string.IsNullOrEmpty(suffix)) return str;
            while (true)
            {
                if (i < j) return str[..i];
                int tmpI = i;
                while (j > 0)
                {
                    j--; i--;
                    if (str[i] != suffix[j]) return str[..tmpI];
                }
                j = suffix.Length;
            }
        }

        /// <summary>
        /// Check whether the enum object has the specified flag (32-bit version).
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="enumObj"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool QHasFlag32<T>(this T enumObj, T target) where T : struct, Enum
        {
            return (Unsafe.As<T, int>(ref enumObj) & Unsafe.As<T, int>(ref target)) == Unsafe.As<T, int>(ref target);
        }
        /// <summary>
        /// Check whether the enum object has any of the specified flags (32-bit version).
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="enumObj"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool QExistFlag32<T>(this T enumObj, T target) where T : struct, Enum
        {
            return (Unsafe.As<T, int>(ref enumObj) & Unsafe.As<T, int>(ref target)) != 0;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T[] Fill<T>(this T[] array, T value)
        {
            Array.Fill(array, value);
            return array;
        }

        /// <summary>
        /// Give a sentence, if multiple space appears between 2 words, replace it with 1 space.
        /// </summary>
        /// <param name="sentence"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string NormalizeSpaces(this string sentence)
        {
            return MatchMultipleSpace().Replace(sentence.Trim(), " ");
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string ToString(this object obj, string? format)
        {
            return string.Format("{0:" + (format ?? "G") + "}", obj);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ContainsAny(this string src, params char[] chars)
        {
            foreach (char ch in chars) if (src.Contains(ch, StringComparison.Ordinal)) return true;
            return false;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAny<T>(this T src, params T[] list) where T : IEquatable<T>
        {
            foreach (T obj in list) if (obj.Equals(src)) return true;
            return false;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAny<T>(this T src, HashSet<T> list) where T : IEquatable<T>
        {
            return list.Contains(src);
        }
        public static char[] ReadChars(this Stream stream, int offset, int count)
        {
            byte[] bytes = new byte[count << 1];
            count = Math.Min(count, stream.Read(bytes, offset, count << 1) >> 1);
            char[] chars = new char[count];
            for (int i = 0; i < count; i++) chars[i] = BitConverter.ToChar(bytes, i << 1);
            return chars;
        }

#nullable enable
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsBackspace([NotNullWhen(true)] this string? value)
        {
            if (value is null) return false;
            if (value.Length == 0) return false;
            for (int i = 0; i < value.Length; i++) if (value[i] != '\b') return false;
            return true;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool NotNullOrEmpty([NotNullWhen(true)] this string? value)
        {
            return !string.IsNullOrEmpty(value);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNullOrEmpty([NotNullWhen(false)] this string? value)
        {
            return string.IsNullOrEmpty(value);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string? NullIfEmpty(this string? value)
        {
            if (value.IsNullOrEmpty()) return null;
            return value;
        }
#nullable disable
        /// <summary>
        /// Find the last occurrence of any char given in the string, or -1 if nothing is found.
        /// </summary>
        /// <param name="src"></param>
        /// <param name="chars"></param>
        /// <returns></returns>
        public static int LastIndexOfAny(this string src, params char[] chars)
        {
            if (chars.Length < 6)
            {
                for (int i = src.Length - 1; i >= 0; i--)
                    for (int j = 0; j < chars.Length; j++)
                        if (src[i] == chars[j]) return i;
                return -1;
            }
            HashSet<char> charsTable = [.. chars];
            for (int i = src.Length - 1; i >= 0; i--)
                if (charsTable.Contains(src[i])) return i;
            return -1;
        }
        public static string ToLowerCamel(this string src)
        {
            if (string.IsNullOrEmpty(src)) return src;
            if (char.IsUpper(src, 0))
            {
                return char.ToLowerInvariant(src[0]) + src[1..];
            }
            return src;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this Vector4 color)
        {
            return new Color(color);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this Vector3 color)
        {
            return new Color(color);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Foreach<T>(this T[] array, Action<T> action)
        {
            for (int i = 0; i < array.Length; i++) action.Invoke(array[i]);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Foreach<T>(this IEnumerable<T> source, Action<T> action)
        {
            Foreach([.. source], action);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Foreach<T>(this IEnumerator<T> source, Action<T> action)
        {
            while (source.MoveNext())
            {
                action.Invoke(source.Current);
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T[] Copy<T>(this T[] array)
        {
            T[] result = new T[array.Length];
            array.CopyTo(result, 0);
            return result;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RemoveAll<T, U>(this List<T> source, Predicate<U> predicate)
        {
            source.RemoveAll(s =>
            {
                if (s is not U u) return false;
                return predicate.Invoke(u);
            });
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RemoveAll<T, U>(this List<T> source)
        {
            source.RemoveAll(s =>
            {
                return s is U;
            });
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasParameterlessConstructor(this Type type)
        {
            ConstructorInfo constructor = type.GetConstructor(Type.EmptyTypes);
            return constructor != null;
        }

        [System.Text.RegularExpressions.GeneratedRegex(@"\s+")]
        private static partial System.Text.RegularExpressions.Regex MatchMultipleSpace();

        public static PropertyInfo[] GetAllProperties(this Type type, BindingFlags bindingFlags)
        {
            List<PropertyInfo> properties = [];

            if (type.IsInterface)
            {
                HashSet<Type> visited = [];
                Queue<Type> queue = new(); queue.Enqueue(type);
                while (queue.Count > 0)
                {
                    Type t = queue.Dequeue();
                    properties.AddRange(t.GetProperties(bindingFlags | BindingFlags.DeclaredOnly));
                    foreach (Type i in t.GetInterfaces())
                    {
                        if (visited.Add(i)) queue.Enqueue(i);
                    }
                }
            }
            else
                while (type != null)
                {
                    properties.AddRange(type.GetProperties(bindingFlags | BindingFlags.DeclaredOnly));

                    type = type.BaseType;
                }

            return [.. properties];
        }
    }
}