using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Burst;
using System.Diagnostics;

namespace DigitalTrees.SimNative
{
    /// Учёт native-памяти арен (только управляемый код): для проверки утечек.
    public static class Mem { public static long Bytes; public static int Blocks; }

    public static class Dir
    {
        public static int Dx(int d) { return d == 1 ? 1 : d == 3 ? -1 : 0; }
        public static int Dy(int d) { return d == 0 ? 1 : d == 2 ? -1 : 0; }
    }

    public enum CellKind : byte { Empty, Ground, Tree, Bud, Seed }

    /// Указатель + длина. Под SIM_CHECKS проверка границ (исключение), иначе нулевые накладные.
    public unsafe struct Arr<T> where T : unmanaged
    {
        public T* P; public int Len;
        public int Length { [MethodImpl(MethodImplOptions.AggressiveInlining)] get { return Len; } }
        public ref T this[int i]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
#if SIM_CHECKS
                if ((uint)i >= (uint)Len) return ref SimChecks.Bad<T>(i, Len);
#endif
                return ref P[i];
            }
        }
    }

    /// Владелец всех фиксированных блоков мира (Malloc Persistent, выравнивание 16). Dispose освобождает всё.
    public sealed unsafe class Arena : IDisposable
    {
        readonly List<IntPtr> blocks = new List<IntPtr>();
        public long Bytes;

        public Arr<T> New<T>(long n, bool clear) where T : unmanaged
        {
            long size = Math.Max(1L, n) * UnsafeUtility.SizeOf<T>();
            void* p = UnsafeUtility.Malloc(size, 16, Allocator.Persistent);
            if (clear) UnsafeUtility.MemClear(p, size);
            blocks.Add((IntPtr)p); Bytes += size; Mem.Bytes += size; Mem.Blocks++;
            return new Arr<T> { P = (T*)p, Len = (int)n };
        }

        public void Dispose()
        {
            for (int i = 0; i < blocks.Count; i++) UnsafeUtility.Free((void*)blocks[i], Allocator.Persistent);
            Mem.Bytes -= Bytes; Mem.Blocks -= blocks.Count;
            blocks.Clear(); Bytes = 0;
        }
    }

    /// Проверки границ (SIM_CHECKS). Нарушение: счётчик + запись первого случая; чтение/запись уходят в безопасный адрес.
    /// SharedStatic: единственный разрешённый в Burst вид изменяемой статики.
    public static unsafe class SimChecks
    {
#if SIM_CHECKS
        public const bool Enabled = true;
#else
        public const bool Enabled = false;
#endif
        sealed class FlagKey { }
        sealed class InfoKey { }
        sealed class DummyKey { }
        static readonly SharedStatic<int> flag = SharedStatic<int>.GetOrCreate<FlagKey>();
        static readonly SharedStatic<long> info = SharedStatic<long>.GetOrCreate<InfoKey>();
        static readonly SharedStatic<long> dummy = SharedStatic<long>.GetOrCreate<DummyKey>();

        public static int Count { get { return flag.Data; } }
        public static string Last
        {
            get { long v = info.Data; return "индекс " + (int)v + ", длина " + (int)(v >> 32); }
        }
        public static void Reset() { flag.Data = 0; info.Data = 0; }

        public static void Fail(int i, int len)
        {
            flag.Data++;
            if (flag.Data == 1) info.Data = ((long)len << 32) | (uint)i;
        }

        /// Адрес «мусорной» ячейки: все типы элементов Arr не больше 8 байт.
        public static ref T Bad<T>(int i, int len) where T : unmanaged
        {
            Fail(i, len);
            return ref *(T*)dummy.UnsafeDataPointer;
        }

        /// Проверка диапазона для сырых копий и срезов (вызов вырезается компилятором без SIM_CHECKS).
        [System.Diagnostics.Conditional("SIM_CHECKS")]
        public static void Range(int len, int start, int n)
        {
            if (start < 0 || n < 0 || (long)start + n > len) Fail(start, len);
        }
    }

    public static class Rounding
    {
        /// Точный аналог Math.Round(x, MidpointRounding.AwayFromZero) без Math.Round (для Burst).
        /// a − floor(a) вычисляется точно, поэтому 0.49999999999999994 даёт 0.
        public static double RoundHalfAway(double x)
        {
            double a = Math.Abs(x), f = Math.Floor(a), r = a - f;
            double res = r >= 0.5 ? f + 1.0 : f;
            return x < 0 ? -res : res;
        }
    }

    /// xoshiro128**, зерно через splitmix64 (тот же алгоритм и порядок, что в SimRef.Rng).
    public struct Rng
    {
        uint s0, s1, s2, s3;

        public Rng(long seed)
        {
            ulong x = unchecked((ulong)seed);
            s0 = SplitMix(ref x); s1 = SplitMix(ref x); s2 = SplitMix(ref x); s3 = SplitMix(ref x);
            if ((s0 | s1 | s2 | s3) == 0) s0 = 1;
        }

        static uint SplitMix(ref ulong x)
        {
            unchecked
            {
                x += 0x9E3779B97F4A7C15UL;
                ulong z = x;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return (uint)((z ^ (z >> 31)) >> 32);
            }
        }

        static uint Rotl(uint v, int k) { return (v << k) | (v >> (32 - k)); }

        public uint NextUInt()
        {
            unchecked
            {
                uint result = Rotl(s1 * 5u, 7) * 9u;
                uint t = s1 << 9;
                s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3; s2 ^= t; s3 = Rotl(s3, 11);
                return result;
            }
        }

        public int NextInt(int n) { return (int)(((ulong)NextUInt() * (ulong)(uint)n) >> 32); }
        public int Range(int lo, int hiIncl) { return lo + NextInt(hiIncl - lo + 1); }
        public double NextDouble() { return NextUInt() * (1.0 / 4294967296.0); }
        public bool Chance(double p) { return NextDouble() < p; }

        /// Фишер–Йетс по a[0..n).
        public unsafe void Shuffle(int* a, int n)
        {
            for (int i = n - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                int t = a[i]; a[i] = a[j]; a[j] = t;
            }
        }

        public unsafe void Shuffle(int[] a, int start, int n) { fixed (int* p = a) Shuffle(p + start, n); }

        
        /// То же, что Shuffle(int*, n), но через Arr (границы проверяются под SIM_CHECKS). Порядок бросков тот же.
        public void Shuffle(Arr<int> a, int start, int n)
        {
            for (int i = n - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                int t = a[start + i]; a[start + i] = a[start + j]; a[start + j] = t;
            }
        }

        public ulong StateHash()
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                h = (h ^ s0) * 1099511628211UL; h = (h ^ s1) * 1099511628211UL;
                h = (h ^ s2) * 1099511628211UL; h = (h ^ s3) * 1099511628211UL;
                return h;
            }
        }
    }
}