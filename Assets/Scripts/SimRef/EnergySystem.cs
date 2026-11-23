// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
namespace DigitalTrees.SimRef
{
    /// Фазы 2–3 (§8.1, §8.3): начисление энергии и голодная смерть. Simulation.Step начисляет энергию внутри TransferSystem.AccrueApply; Accrue остаётся эталоном для тестов.
    public static class EnergySystem
    {
        /// E ← E + income − Upkeep у всех клеток одновременно (спящие тоже платят).
        public static void Accrue(World w)
        {
            var C = w.C; int up = w.P.Upkeep, ru = w.P.RootUpkeep;
            for (int i = 0; i < C.High; i++)
                if (C.Alive[i]) C.Energy[i] += C.Income[i] - (C.IsRoot[i] != 0 ? ru : up);
        }

        /// Клетки с E < 0 удаляются (энергия пропадает). Дерево помечается на проверку связности.
        /// Обход списка строки с конца: swap-remove не пропускает клетки.
        public static void Starve(World w)
        {
            var C = w.C;
            for (int y = C.RowMin; y <= C.RowMax; y++)
            {
                int[] r = C.Rows[y];
                for (int i = C.RowCount[y] - 1; i >= 0; i--)
                {
                    int ci = r[i];
                    if (C.Energy[ci] < 0) w.RemoveCell(ci);
                }
            }
        }
    }
}