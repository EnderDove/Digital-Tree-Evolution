using System;
using System.Collections.Generic;
using System.Text;

namespace DigitalTrees.Sim
{
        /// Формат и порядок обхода зафиксированы: GoldenTable хранит комбинированные хеши именно этого формата (изменение требует перегенерации).
    public static unsafe class FullHash
    {
        public const int Cells = 0, Trees = 1, Seeds = 2, Genomes = 3, Scalars = 4, Rows = 5, Lists = 6, Display = 7, Count = 8;
        public static readonly string[] Names = { "Cells", "Trees", "Seeds", "Genomes", "Scalars", "Rows", "Lists", "Display" };
        public static readonly string[] ScalarNames =
        {
            "Wind", "WindTarget", "WindStep", "WindTicksLeft", "Tick", "Extinctions", "EndedTrees", "BrokenCells", "BrokenTrees",
            "GiveDeaths", "BrokenRecentC", "BrokenRecentT", "DirtyN", "AffectedN", "C.High", "C.Count", "Tr.High", "Tr.Count",
            "S.High", "S.Count", "Rng"
        };

        const ulong Basis = 14695981039346656037UL, Dead = 1UL;

        static ulong Mix(ulong h, ulong v) { h = unchecked((h ^ v) * 0x9E3779B97F4A7C15UL); return h ^ (h >> 32); }
        static ulong U(int v) { return unchecked((ulong)(uint)v); }
        static ulong L(long v) { return unchecked((ulong)v); }
        static ulong D(double v) { return unchecked((ulong)BitConverter.DoubleToInt64Bits(v)); }

        static void Add(ulong[] comp, List<ulong>[] elems, int k, ulong e)
        {
            comp[k] = Mix(comp[k], e);
            if (elems != null) elems[k].Add(e);
        }

        static ulong GenomeHash(SimData* w, int id)
        {
            GenomeRec* r = w->G.Rec(id);
            ulong h = Basis;
            for (int i = 0; i < 160; i++) h = Mix(h, r->D[i]);
            h = Mix(h, r->XferRows); h = Mix(h, r->TreeIdleRows);
            return h;
        }

        static void ScalarValues(SimData* w, ulong[] v)
        {
            v[0] = D(w->Wind); v[1] = D(w->WindTarget); v[2] = D(w->WindStep); v[3] = U(w->WindTicksLeft);
            v[4] = U(w->Tick); v[5] = L(w->Extinctions); v[6] = L(w->EndedTrees); v[7] = L(w->BrokenCells); v[8] = L(w->BrokenTrees);
            v[9] = L(w->GiveDeaths); v[10] = U(w->BrokenRecentC); v[11] = U(w->BrokenRecentT); v[12] = U(w->DirtyN); v[13] = U(w->AffectedN);
            v[14] = U(w->C.High); v[15] = U(w->C.Count); v[16] = U(w->Tr.High); v[17] = U(w->Tr.Count);
            v[18] = U(w->S.High); v[19] = U(w->S.Count); v[20] = w->R.StateHash();
        }

        static ulong FreeList(Arr<int> f, int n)
        {
            ulong e = Mix(Basis, U(n));
            for (int k = 0; k < n; k++) e = Mix(e, U(f[k]));
            return e;
        }

        public static void Compute(Simulation sim, ulong[] comp, List<ulong>[] elems)
        {
            SimData* w = sim.D; ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; ref SeedStore S = ref w->S;
            for (int k = 0; k < Count; k++)
            {
                comp[k] = Basis;
                if (elems != null) { if (elems[k] == null) elems[k] = new List<ulong>(); else elems[k].Clear(); }
            }

            for (int i = 0; i < C.High; i++)
            {
                ulong e = Dead, d = Dead;
                if (C.Alive[i])
                {
                    e = Basis;
                    e = Mix(e, U(C.X[i])); e = Mix(e, U(C.Y[i])); e = Mix(e, U(C.Energy[i])); e = Mix(e, U(C.Income[i]));
                    e = Mix(e, U(C.Gene[i])); e = Mix(e, U(C.IsBud[i])); e = Mix(e, U(C.IsRoot[i])); e = Mix(e, U(C.Anch[i]));
                    e = Mix(e, U(C.Full[i])); e = Mix(e, U(C.Sleep[i])); e = Mix(e, U(C.BirthTick[i])); e = Mix(e, U(C.TreeId[i]));
                    d = Mix(Basis, U(C.LightIn[i]));
                }
                Add(comp, elems, Cells, e); Add(comp, elems, Display, d);
            }

            for (int t = 0; t < Tr.High; t++)
            {
                ulong e = Dead;
                if (Tr.Alive[t])
                {
                    e = Basis;
                    e = Mix(e, U(Tr.Age[t])); e = Mix(e, U(Tr.Y0[t])); e = Mix(e, U(Tr.X0[t])); e = Mix(e, U(Tr.Mass[t]));
                    e = Mix(e, U(Tr.Height[t])); e = Mix(e, L(Tr.Energy[t])); e = Mix(e, U(Tr.Supply[t])); e = Mix(e, U(Tr.Demand[t]));
                    e = Mix(e, U(Tr.Water[t])); e = Mix(e, U(Tr.Cells[t])); e = Mix(e, Tr.Dirty[t] ? 1UL : 0UL);
                    e = Mix(e, U(Tr.SupMin[t])); e = Mix(e, U(Tr.SupMax[t]));
                    e = Mix(e, D(Tr.Com[t])); e = Mix(e, D(Tr.Lean[t])); e = Mix(e, D(Tr.Margin[t]));
                }
                Add(comp, elems, Trees, e);
            }

            for (int si = 0; si < S.High; si++)
            {
                ulong e = Dead;
                if (S.Alive[si])
                {
                    e = Basis;
                    e = Mix(e, U(S.X[si])); e = Mix(e, U(S.Y[si])); e = Mix(e, U(S.Energy[si])); e = Mix(e, U(S.Life[si])); e = Mix(e, U(S.RestAt[si]));
                }
                Add(comp, elems, Seeds, e);
            }

            for (int t = 0; t < Tr.High; t++) Add(comp, elems, Genomes, Tr.Alive[t] ? GenomeHash(w, Tr.GenId[t]) : Dead);
            for (int si = 0; si < S.High; si++) Add(comp, elems, Genomes, S.Alive[si] ? GenomeHash(w, S.GenId[si]) : Dead);

            var sc = new ulong[ScalarNames.Length];
            ScalarValues(w, sc);
            for (int i = 0; i < sc.Length; i++) Add(comp, elems, Scalars, sc[i]);

            for (int y = 0; y < w->H; y++)
            {
                int n = C.RowCount[y];
                ulong e = Mix(Basis, U(n));
                for (int k = 0; k < n; k++) e = Mix(e, U(C.Rows[y * C.Stride + k]));
                Add(comp, elems, Rows, e);
            }

            Add(comp, elems, Lists, FreeList(C.FreeStk, C.FreeN));
            Add(comp, elems, Lists, FreeList(Tr.FreeStk, Tr.FreeN));
            Add(comp, elems, Lists, FreeList(S.FreeStk, S.FreeN));
            for (int t = 0; t < Tr.High; t++)
            {
                ulong e = Dead;
                if (Tr.Alive[t])
                {
                    e = Basis; int cnt = 0;
                    for (int c = Tr.Head[t]; c >= 0 && cnt <= C.High; c = C.Next[c]) { e = Mix(e, U(c)); cnt++; }
                    e = Mix(e, U(cnt));
                }
                Add(comp, elems, Lists, e);
            }
        }

        public static string Describe(Simulation sim, int comp, int idx)
        {
            SimData* w = sim.D; ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; ref SeedStore S = ref w->S;
            switch (comp)
            {
                case Cells: case Display:
                    if (idx >= C.High) return "индекс за пределами High";
                    if (!C.Alive[idx]) return "клетка " + idx + ": мертва";
                    return "клетка " + idx + ": X=" + C.X[idx] + " Y=" + C.Y[idx] + " E=" + C.Energy[idx] + " income=" + C.Income[idx] +
                        " gene=" + C.Gene[idx] + " bud=" + C.IsBud[idx] + " root=" + C.IsRoot[idx] + " anch=" + C.Anch[idx] +
                        " full=" + C.Full[idx] + " sleep=" + C.Sleep[idx] + " birth=" + C.BirthTick[idx] + " tree=" + C.TreeId[idx] + " lightIn=" + C.LightIn[idx];
                case Trees:
                    if (idx >= Tr.High) return "индекс за пределами High";
                    if (!Tr.Alive[idx]) return "дерево " + idx + ": мертво";
                    return "дерево " + idx + ": age=" + Tr.Age[idx] + " Y0=" + Tr.Y0[idx] + " X0=" + Tr.X0[idx] + " mass=" + Tr.Mass[idx] +
                        " height=" + Tr.Height[idx] + " E=" + Tr.Energy[idx] + " supply=" + Tr.Supply[idx] + " demand=" + Tr.Demand[idx] +
                        " water=" + Tr.Water[idx] + " cells=" + Tr.Cells[idx] + " dirty=" + Tr.Dirty[idx] + " sup=[" + Tr.SupMin[idx] + "," + Tr.SupMax[idx] +
                        "] com=" + Tr.Com[idx].ToString("R") + " lean=" + Tr.Lean[idx].ToString("R") + " margin=" + Tr.Margin[idx].ToString("R");
                case Seeds:
                    if (idx >= S.High) return "индекс за пределами High";
                    if (!S.Alive[idx]) return "Seed " + idx + ": мёртв";
                    return "Seed " + idx + ": X=" + S.X[idx] + " Y=" + S.Y[idx] + " E=" + S.Energy[idx] + " life=" + S.Life[idx] + " restAt=" + S.RestAt[idx];
                case Genomes:
                    return idx < Tr.High ? "геном дерева " + idx : "геном Seed " + (idx - Tr.High);
                case Scalars:
                {
                    var sc = new ulong[ScalarNames.Length]; ScalarValues(w, sc);
                    if (idx >= sc.Length) return "индекс за пределами";
                    return ScalarNames[idx] + " = " + (idx < 3 ? BitConverter.Int64BitsToDouble(unchecked((long)sc[idx])).ToString("R") : sc[idx].ToString());
                }
                case Rows:
                {
                    if (idx >= w->H) return "индекс за пределами";
                    var sb = new StringBuilder("строка " + idx + ": " + C.RowCount[idx] + " клеток [");
                    for (int k = 0; k < C.RowCount[idx] && k < 16; k++) sb.Append(k > 0 ? " " : "").Append(C.Rows[idx * C.Stride + k]);
                    return sb.Append(C.RowCount[idx] > 16 ? " …]" : "]").ToString();
                }
                case Lists:
                {
                    if (idx < 3)
                    {
                        Arr<int> f = idx == 0 ? C.FreeStk : idx == 1 ? Tr.FreeStk : S.FreeStk; int n = idx == 0 ? C.FreeN : idx == 1 ? Tr.FreeN : S.FreeN;
                        var sb = new StringBuilder((idx == 0 ? "free клеток" : idx == 1 ? "free деревьев" : "free Seed") + ": " + n + " [");
                        for (int k = Math.Max(0, n - 12); k < n; k++) sb.Append(k > Math.Max(0, n - 12) ? " " : "").Append(f[k]);
                        return sb.Append("] (последние 12, вершина справа)").ToString();
                    }
                    int t = idx - 3;
                    if (t >= Tr.High) return "индекс за пределами";
                    if (!Tr.Alive[t]) return "дерево " + t + ": мертво";
                    var s2 = new StringBuilder("дерево " + t + ", Head-список: "); int cnt = 0;
                    for (int c = Tr.Head[t]; c >= 0 && cnt < 24; c = C.Next[c]) { s2.Append(cnt > 0 ? " " : "").Append(c); cnt++; }
                    return s2.ToString();
                }
            }
            return "";
        }
    }
}