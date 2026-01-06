using AuraEngine.Framework;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Security.Cryptography;
using System.Text;
using static System.MathF;

namespace AuraEngine.Utilities
{
    public static class MathUtil
    {
        extension(float f)
        {
            public vec2 XX => new(f, f);
            public vec3 XXX => new(f, f, f);
            public vec4 XXXX => new(f, f, f, f);
        }
        extension(vec2i vec)
        {
            public static vec2i vec2i(int x, int y)
            {
                return new vec2i(x, y);
            }
            public static vec2i operator *(vec2i left, int right)
            {
                return new vec2i(left.X * right, left.Y * right);
            }
            public static vec2i operator *(int left, vec2i right)
            {
                return new vec2i(left * right.X, left * right.Y);
            }
            public static vec2i operator /(vec2i left, vec2i right)
            {
                return new vec2i(left.X / right.X, left.Y / right.Y);
            }
            public static vec2i operator /(vec2i left, int right)
            {
                return new vec2i(left.X / right, left.Y / right);
            }
        }
        extension(vec2 vec)
        { 
            public float DirectionDeg
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => Atan2(vec.Y, vec.X) / MathF.PI * 180;
            }

            public float DirectionRad
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => Atan2(vec.Y, vec.X);
            }
            public vec2 RHandNormal
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get
                {
                    return vec2.Normalize(new(-vec.Y, vec.X));  
                }
            } 

            /// <summary>
            /// returns (1, 1)
            /// </summary>
            public static vec2 Quadrant1 => new(1, 1);

            /// <summary>
            /// returns (-1, 1)
            /// </summary>
            public static vec2 Quadrant2 => new(-1, 1);

            /// <summary>
            /// returns (-1, -1)
            /// </summary>
            public static vec2 Quadrant3 => new(-1, -1);

            /// <summary>
            /// returns (1, -1)
            /// </summary>
            public static vec2 Quadrant4 => new(1, -1);
            public static Matrix operator *(vec2 left, Matrix right)
            {
                return Matrix.CreateTranslation(left.X, left.Y, 0) * right;
            }
            public static Matrix operator *(Matrix left, vec2 right)
            {
                return left * Matrix.CreateTranslation(right.X, right.Y, 0);
            }
            public static vec2 operator +(vec2i left, vec2 right)
            {
                return new vec2(left.X + right.X, left.Y + right.Y);
            }
            public static vec2 operator +(vec2 left, vec2i right)
            {
                return new vec2(left.X + right.X, left.Y + right.Y);
            }
            public static vec2 operator -(vec2i left, vec2 right)
            {
                return new vec2(left.X - right.X, left.Y - right.Y);
            }
            public static vec2 operator -(vec2 left, vec2i right)
            {
                return new vec2(left.X - right.X, left.Y - right.Y);
            } 
        } 

        internal static Random rander = new();
        public const float PI = 3.141592f;

        /// <summary>
        /// Get bits from seed. Low bit is inclusive. High bit is exclusive.<br/>
        /// </summary>
        /// <param name="seed"></param>
        /// <param name="low"></param>
        /// <param name="high"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static SeedType Bits(this SeedType seed, int low, int high)
        {
            return (seed >> low) & ((1UL << (high - low + 1)) - 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SmoothStep(float l, float r, float x)
        {
            x = Clamp(0.0f, (x - l) / (r - l), 1.0f);
            return x * x * (3 - 2 * x);
        }

        public static bool InTriangle(vec2 v1, vec2 v2, vec2 v3, vec2 target)
        {
            vec2 l1 = v2 - v1, l2 = v3 - v2, l3 = v1 - v3;
            vec2 d1 = target - v1, d2 = target - v2, d3 = target - v3;
            float re1 = l1.Cross(d1), re2 = l2.Cross(d2);
            bool sg1 = re1 > 0, sg2 = re2 > 0;
            if (sg1 ^ sg2) return false;
            float re3 = l3.Cross(d3);
            bool sg3 = re3 > 0;
            if (sg1 ^ sg3) return false;
            return true;
        }
        public static bool InPolygon(vec2[] vertices, vec2 target)
        {
            int n = vertices.Length;
            bool flag = false;
            for (int i = 0; i < n; i++)
            {
                vec2 u1 = vertices[i], u2 = vertices[(i + 1) % n];
                if (u1.Y == u2.Y) continue;
                if (u1.Y > u2.Y) (u1, u2) = (u2, u1);
                vec2 v = u2 - u1;
                vec2 w = target - u1;
                if (v.Cross(w) < 0 && target.Y >= u1.Y && target.Y < u2.Y)
                {
                    flag = !flag;
                }
            }
            return flag;
        }
        public static int DecimalPlace(float number)
        {
            string numberString = number.ToString();
            int decimalPointIndex = numberString.IndexOf('.');
            if (decimalPointIndex < 0)
            {
                return 0;
            }
            else
            {
                return numberString.Length - decimalPointIndex - 1;
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float RotationDist(float rot1, float rot2)
        {
            return Min((rot1 + 360 - rot2) % 360, (rot2 + 360 - rot1) % 360);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Project(vec2 origin, vec2 vec)
        {
            return vec2.Dot(origin, vec) / origin.Length();
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static vec2 Transfer(Matrix matrix, vec2 origin)
        {
            return new(origin.X * matrix.M11 + origin.Y * matrix.M21 + matrix.M41, origin.X * matrix.M12 + origin.Y * matrix.M22 + matrix.M42);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static vec2 RotateDeg(vec2 origin, float rot_deg)
        {
            float len = origin.Length(); float angle = origin.DirectionDeg;
            return Polar(len, angle + rot_deg);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static vec2 RotateRad(vec2 origin, float rad)
        {
            float len = origin.Length(); float angle = Atan2(origin.Y, origin.X);
            return new vec2(MathF.Cos(angle + rad) * len, Sin(angle + rad) * len);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float MinRotate(float rot1, float rot2)
        {
            if (Abs(rot1 - rot2) <= 0.00001f) return 0.0f;
            float a1 = (rot2 + 360 - rot1) % 360;
            return a1 <= 180 ? a1 : -((rot1 + 360 - rot2) % 360);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SignedPow(float timeDel, float v)
        {
            return timeDel >= 0 ? Pow(timeDel, v) : -Pow(-timeDel, v);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Direction(vec2 start, vec2 end)
        {
            return Atan2((end - start).Y, (end - start).X) / MathF.PI * 180;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Sigmoid01(float val)
        {
            return (Tanh(val * 6 - 3) / 0.99505f + 1) / 2f;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Cross(this vec2 vec, vec2 vec2)
        {
            return vec.X * vec2.Y - vec.Y * vec2.X;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Clamp(int min, int val, int max)
        {
            if (min > max)
            {
                var tmp = min; min = max; max = tmp;
            }
            return val > max ? max : (val < min ? min : val);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp(float min, float val, float max)
        {
            if (min > max)
            {
                var tmp = min; min = max; max = tmp;
            }
            return val > max ? max : (val < min ? min : val);
        }
        /// <summary>
        /// Degree -> Radian
        /// </summary>
        /// <param name="angleDeg"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float AngleRad(float angleDeg)
        {
            return (float)(angleDeg / 180 * Math.PI);
        }
        /// <summary>
        /// Radian -> Degree
        /// </summary>
        /// <param name="angleRad"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float AngleDeg(float angleRad)
        {
            return (float)(angleRad / Math.PI * 180);
        }
        /// <summary>
        /// Get a vector from polar coordinates. <br/>
        /// </summary>
        /// <param name="angleDeg"></param>
        /// <param name="length"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static vec2 Polar(float angleDeg, float length)
        {
            return new vec2((float)Math.Cos(AngleRad(angleDeg)) * length, (float)Math.Sin(AngleRad(angleDeg)) * length);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetDistance(vec2 P1, vec2 P2)
        {
            float dx = P1.X - P2.X, dy = P1.Y - P2.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float PointToLineDistance(vec2 P1, vec2 Line1, vec2 Line2)
        {
            vec2 linevec = Line2 - Line1, pointvec = P1 - Line1;
            var d = vec2.Dot(linevec, pointvec) / linevec.Length();
            return Sqrt(Pow(pointvec.Length(), 2) - Pow(d, 2));
        }
        public static float PointToSegDistance(vec2 P1, vec2 Line1, vec2 Line2)
        {
            vec2 linevec = Line2 - Line1, pointvec = P1 - Line1;
            var c = vec2.Dot(linevec, pointvec);
            if (c <= 0) return pointvec.Length();
            var d = Pow(linevec.Length(), 2);
            if (c >= d) return (P1 - Line2).Length();
            var r = c / d;
            var px = Line1.X + (Line2.X - Line1.X) * r;
            var py = Line1.Y + (Line2.Y - Line1.Y) * r;
            var point_shadow = new vec2(px, py);
            return (P1 - point_shadow).Length();
        }
        /// <summary>
        /// Get a random integer in the range [x, y]. <br/>
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetRandom(RandomDevice rander, float x, float y)
        {
            SeedType s = rander.Next();
            return (s * 1.0f / SeedType.MaxValue) * (y - x) + x;
        }
        /// <summary>
        /// Get a random integer in the range [x, y]. <br/>
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetRandom(RandomDevice rander, int x, int y)
        {
            SeedType s = rander.Next();
            return ((int)(s & 0x7FFFFFFF) % (y - x + 1) + x);
        }
        /// <summary>
        /// Get a random integer in the range [x, y]. <br/>
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetRandom(int x, int y)
        {
            return rander.Next(x, y + 1);
        }
        /// <summary>
        /// Get a random integer in the range [x, y]. <br/>
        /// </summary>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetRandom(SeedType seed, int x, int y)
        {
            int range = (y - x + 1);
            ulong hash = (ulong)(x * 73856093 ^ y * 19349663 ^ (long)seed);

            hash ^= hash >> 33;
            hash *= 0xff51afd7ed558ccdL;
            hash ^= hash >> 33;
            hash *= 0xc4ceb9fe1a85ec53L;
            hash ^= hash >> 33;

            return (int)(hash & 0x7FFFFFFF) % range + x;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetRandom(SeedType seed, float x, float y)
        { 
            ulong hash = 
                Unsafe.As<float, uint>(ref x) * 73856093ul ^ 
                Unsafe.As<float, uint>(ref y) * 19349663ul ^ 
                seed;

            hash ^= hash >> 33;
            hash *= 0xff51afd7ed558ccdL;
            hash ^= hash >> 33;
            hash *= 0xc4ceb9fe1a85ec53L;
            hash ^= hash >> 33;

            return Lerp(x, y, hash * 1.0f / ulong.MaxValue);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetRandom(float x, float y)
        {
            return MathHelper.LerpPrecise(x, y, (float)rander.NextDouble());
        }
        /// <summary>
        /// Return random value in provided parameters
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="inputs"></param>
        /// <returns></returns>
        public static T RandIn<T>(params T[] inputs)
        {
            return inputs[GetRandom(0, inputs.Length - 1)];
        }
        /// <summary>
        /// Return random value in provided parameters
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="inputs"></param>
        /// <returns></returns>
        public static T RandIn<T>(SeedType seed, params T[] inputs)
        {
            return inputs[GetRandom(seed, 0, inputs.Length - 1)];
        }
        public static void Shuffle<T>(this T[] array, SeedType seed)
        {
            const SeedType a = 1664525;
            const SeedType c = 1013904223;
            const SeedType m = 1L << 32;

            SeedType state = seed;

            for (uint i = (uint)array.Length - 1; i > 0; i--)
            {
                unchecked { state = (a * state + c) % m; }

                int j = (int)(state % (i + 1));

                (array[i], array[j]) = (array[j], array[i]);
            }
        }

        internal static float Cos(vec2 a, vec2 b)
        {
            return vec2.Dot(a, b) / (a.Length() * b.Length());
        }
         
        public static float InvSqrt(float x)
        {  
            if (Avx.IsSupported)
            {
                var vec = Vector128.Create(x);
                var invSqrt = Avx.ReciprocalSqrtScalar(vec);
                return invSqrt.ToScalar();
            }
            const float threehalfs = 1.5f;
            float x2 = x * 0.5f; 
            int i = BitConverter.SingleToInt32Bits(x); 
            i = 0x5f3759df - (i >> 1); 
            float y = BitConverter.Int32BitsToSingle(i); 
            y *= (threehalfs - (x2 * y * y));
            return y;
        }

        public static uint StringHashEx(string s)
        {
            ulong partA = GetHashCode(s);
            ulong hashResult1 = QuickPow(97, partA);
            uint hashResult2 = Convert.ToUInt32(hashResult1 % (1u << 31));
            return hashResult2;
        }
        public static ulong StringHashExLong(string s)
        {
            ulong partA = GetHashCode(s);
            ulong hashResult1 = QuickPow(97, partA);
            return hashResult1;
        }
        private static ulong GetHashCode(string s)
        {
            ulong res = 0;
            for (int i = 0; i < s.Length; i++) { res = res * 131 + Convert.ToUInt64((int)s[i]); }
            return res;
        }
        public static ulong QuickPow(ulong a, ulong b)
        {
            ulong ret = 1, pow = a;

            while (b != 0)
            {
                if ((b & 1) == 1) ret *= pow;
                pow *= pow;
                b /= 2;
            }
            return ret;
        }
        public static ulong QuickPow(ulong a, ulong b, ulong mod)
        {
            ulong ret = 1, pow = a;

            while (b != 0)
            {
                if ((b & 1) == 1) ret = pow * ret % mod;
                pow = pow * pow % mod;
                b /= 2;
            }
            return ret;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Posmod(float a, float b)
        {
            var value = a % b;
            while ((value < 0 && b > 0) || (value > 0 && b < 0))
                value += b;
            return value;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Posmod(int a, int b)
        {
            var value = a % b;
            while ((value < 0 && b > 0) || (value > 0 && b < 0))
                value += b;
            return value;
        }
        public static vec2 ClosestPointOnEdge(vec2 Point, vec2 LinePoint1, vec2 LinePoint2)
        {
            vec2 result;
            var dx = LinePoint2.X - LinePoint1.X;
            var dy = LinePoint2.Y - LinePoint1.Y;
            var lengthSqr = dx * dx + dy * dy;

            if (lengthSqr <= 0)
                result = new(LinePoint1.X, LinePoint1.Y);
            else
            {
                var t = Clamp(0, dx * (Point.X - LinePoint1.X) + dy * (Point.Y - LinePoint1.Y), 1);
                result = new(LinePoint1.X + t * dx, LinePoint1.Y + t * dy);
            }
            return result;
        }
        public static string Encrypt(string password, string rsaKeyPublic)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(password);
            RSACryptoServiceProvider rsa = new();
            rsa.FromXmlString(rsaKeyPublic);
            byte[] encrypted = rsa.Encrypt(bytes, false);
            return Convert.ToBase64String(encrypted);
        }
        public static string Decrypt(string base64Origin, string rsaKeyPrivate)
        {
            RSACryptoServiceProvider rsa = new();
            rsa.FromXmlString(rsaKeyPrivate);

            byte[] buffer = Convert.FromBase64String(base64Origin);
            byte[] DecryptBuffer = rsa.Decrypt(buffer, false);
            string str = Encoding.UTF8.GetString(DecryptBuffer);

            return str;
        }

        /// <summary>
        /// Inverse linear interpolation. <br/>
        /// </summary>
        /// <param name="leftBound"></param>
        /// <param name="rightBound"></param>
        /// <param name="x"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float InvLerp(float leftBound, float rightBound, float x)
        {
            return (x - leftBound) / (rightBound - leftBound);
        }
        /// <summary>
        /// Inverse linear interpolation. <br/>
        /// </summary>
        /// <param name="leftBound"></param>
        /// <param name="rightBound"></param>
        /// <param name="x"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double InvLerp(double leftBound, double rightBound, double x)
        {
            return (x - leftBound) / (rightBound - leftBound);
        }
        /// <summary>
        /// Do a linear interpolation.
        /// </summary>
        /// <param name="left">Left bound</param>
        /// <param name="right">Right bound</param>
        /// <param name="scale">When it is 0, returns left. When it is 1, returns right.</param>
        /// <returns>lerp result</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Lerp(float left, float right, float scale)
        {
            return left + (right - left) * scale;
        }

        /// <summary>
        /// Given positive v1 and v2. <br/>
        /// If value is positive, return MathHelper.Clamp(value, v1, v2), <br/> 
        /// else return MathHelper.Clamp(value, -v2, -v1)
        /// </summary>
        /// <param name="minimum"></param>
        /// <param name="value"></param>
        /// <param name="maximum"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float AbsClamp(float minimum, float value, float maximum)
        {
            if (value >= 0) return MathHelper.Clamp(value, minimum, maximum);
            else return MathHelper.Clamp(value, -maximum, -minimum);
        }
    }
}
