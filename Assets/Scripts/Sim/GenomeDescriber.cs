using System.Globalization;
using System.Text;

namespace DigitalTrees.Sim
{
    /// Тексты подсказок по таблице генома (§12–§15). Чистый C#, без UnityEngine.
    /// Источник формул: Conditions.cs (условия, таблицы KindOf/OpOf), Commands.cs (команды), Growth.cs (рост), значения берутся из SimParams.
    /// DEVIATION: в тексте разметка TMP (<b>, <color>), потому что подсказка показывается в TMP_Text.
    public static class GenomeDescriber
    {
        const string Dim = "#94A3B8";
        static readonly string[] DirLetter = { "U", "R", "D", "L" };
        static readonly string[] DirWord = { "вверх", "вправо", "вниз", "влево" };
        static readonly string[] DirStep = { "y+1", "x+1", "y−1", "x−1" };
        static readonly string[] DirFrom = { "сверху", "справа", "снизу", "слева" };
        static readonly string[] Op = { ">", "<", "=", "" };
        static readonly string[] SensorDir = { "вниз", "влево", "вправо" };
        static readonly string[] State =
        {
            "Empty или Seed", "своя клетка дерева", "чужая клетка дерева", "Ground (выше верхней строки тоже Ground)"
        };

        /// row = −1: заголовок столбца. col: −1 номер строки (g), 0–3 dirs (U R D L), 4 cnd, 5 condParam, 6 cmd, 7 cmdParam, 8 to, 9 rate.
        /// Результат пишется в sb (предварительно очищается).
        public static void Describe(StringBuilder sb, byte[] d, int row, int col, SimParams p)
        {
            sb.Clear();
            if (row < 0) { Header(sb, col, p); return; }
            int b = row * Genome.Cols;
            switch (col)
            {
                case -1:
                    sb.Append("<b>Строка ").Append(row).Append(" (ген ").Append(row).Append(")</b>\nКлетки с геном ").Append(row)
                      .Append(" выполняют эту строку на каждом тике (кроме тика рождения и пока клетка спит).");
                    break;
                case 0: case 1: case 2: case 3: DirCell(sb, d, row, col, p); break;
                case 4: CondCell(sb, d[b + 4], d[b + 5], p); break;
                case 5: CondParamCell(sb, d[b + 4], d[b + 5], p); break;
                case 6: CmdCell(sb, d, row, p); break;
                case 7: CmdParamCell(sb, d[b + 6], d[b + 7], p); break;
                case 8: ToCell(sb, d, row); break;
                case 9: RateCell(sb, d, row); break;
                default: return;
            }
            Summary(sb, d, row, p);
            TransferLine(sb, d, row);
            sb.Append("</color>");
        }

        // ---------- заголовки ----------

        static void Header(StringBuilder sb, int col, SimParams p)
        {
            switch (col)
            {
                case -1:
                    sb.Append("<b>g — номер гена</b>\nНомер строки генома, 0–15. Клетка с геном g выполняет строку g. Первая клетка дерева всегда g = 0; у отростка g равен значению из столбца направления, по которому он вырос.\nПодсветка строки — ген выбранной клетки, «*» перед номером — клетка является Bud.");
                    break;
                case 0: case 1: case 2: case 3:
                    sb.Append("<b>").Append(DirLetter[col]).Append(" — ").Append(DirWord[col]).Append(" (").Append(DirStep[col]).Append(")</b>\n")
                      .Append("0–15: отросток в эту сторону получит ген с этим номером. 16–31: в эту сторону не растём.\n")
                      .Append("Растёт только Bud и только в клетку Empty или Seed. Цена GrowCost·n = ").Append(p.GrowCost)
                      .Append("·n (n — число разрешённых направлений), росток стартует с ").Append(p.SproutStartEnergy).Append(" энергии.");
                    break;
                case 4:
                    sb.Append("<b>cnd — номер условия (0–63)</b>\n0: условия нет (всегда истинно). 1–3: высота клетки. 4–12: масса, высота, остаток жизни и энергия дерева. 13–21: энергия и приход света клетки, освещённость, тип клетки (ствол, подземная), случайный бросок. 22–27: расстояние до Ground. 28–43: состояние соседа. 44–53: ветер, перекос, положение относительно центра масс, запас устойчивости, вода в грунте. 54–55: водный баланс дерева. 56–57: число своих соседей. 58–63: зарезервированы (всегда ложны).\nИстинно: выполняется команда cmd. Ложно: Bud растёт по dirs этой строки, Tree ничего не делает.");
                    break;
                case 5:
                    sb.Append("<b>par — параметр условия (0–63)</b>\nЭталон для сравнения в условии cnd. Для условий 0, 17–20 и 28–43 не используется.");
                    break;
                case 6:
                    sb.Append("<b>cmd — команда (0–31)</b>\nВыполняется, когда условие строки истинно (в этот тик клетка больше ничего не делает и не растёт).\n0–15: расти по строке N. 16–19: передать энергию вверх / вправо / вниз / влево. 20: спячка. 21: отбросить Seed. 22: умереть. 23–26: забрать энергию сверху / справа / снизу / слева. 27–31: нет действия.");
                    break;
                case 7:
                    sb.Append("<b>par — параметр команды (0–63)</b>\nПередача: до TransferFactor·par = ").Append(p.TransferFactor).Append("·par. Забор: до PullFactor·par = ")
                      .Append(p.PullFactor).Append("·par. Спячка: число тиков. «Умереть»: доля энергии par/63. Для команд 0–15, 21 и 27–31 не используется.");
                    break;
                case 8:
                    sb.Append("<b>to — кому передавать энергию (0–15)</b>\n0: никому. 1–4: одному соседу (вверх, вправо, вниз, влево). 5–10: двум (вверх+вправо, вверх+вниз, вверх+влево, вправо+вниз, вправо+влево, вниз+влево). 11–14: трём (без левого, без нижнего, без правого, без верхнего). 15: всем четырём.\nПередача идёт каждый тик, не командой, и только своим клеткам.");
                    break;
                case 9:
                    sb.Append("<b>rate — сколько отдавать за тик (0–63)</b>\nВся сумма за тик, а не на одного соседа: делится поровну между существующими своими соседями в выбранных направлениях (по floor(rate/k)), остаток остаётся у клетки. Клетка отдаёт не больше, чем у неё сверх содержания на следующий тик (Upkeep, у корней RootUpkeep): при нехватке энергии отдаёт меньше или ничего, но от передачи не умирает.");
                    break;
            }
        }

        // ---------- ячейки ----------

        static void DirCell(StringBuilder sb, byte[] d, int row, int dir, SimParams p)
        {
            int v = d[row * Genome.Cols + dir];
            sb.Append("<b>").Append(DirLetter[dir]).Append(" = ").Append(v);
            if (v > 15)
            {
                sb.Append(": в эту сторону не растём</b>\nЗначения 16–31 запрещают рост ").Append(DirWord[dir]).Append('.');
                return;
            }
            sb.Append(": расти ").Append(DirWord[dir]).Append(" с геном ").Append(v).Append("</b>");
            sb.Append("\nКогда эта строка растит Bud (условие ложно или «расти по строке ").Append(row)
              .Append("» из любой строки), в клетку ").Append(DirWord[dir]).Append(" (").Append(DirStep[dir])
              .Append(") вырастет новая Bud с геном ").Append(v).Append(", если там Empty или Seed (не Ground, не дерево, не за верхней границей).");
            int k = GrowCount(d, row);
            sb.Append("\nЦена GrowCost·n = ").Append(p.GrowCost).Append("·n за все разрешённые направления сразу (в строке направлений роста: ")
              .Append(k).Append(", то есть до ").Append(p.GrowCost * k).Append("). Росток стартует с ").Append(p.SproutStartEnergy).Append(" энергии.");
        }

        static void CondCell(StringBuilder sb, int c, int cp, SimParams p)
        {
            sb.Append("<b>cnd = ").Append(c).Append("</b>");
            if (c == 0)
            {
                sb.Append("\nУсловия нет: всегда истинно. Строка всегда выполняет команду cmd, dirs этой строки для роста не используются (только если на строку ссылается «расти по строке N» из другой).");
                return;
            }
            var k = CondTables.KindOf(c);
            if (k == CondKind.Reserved)
            {
                sb.Append("\nЗарезервировано: условие всегда ложно, поэтому Bud растёт по dirs этой строки, а Tree ничего не делает.");
                return;
            }
            sb.Append("\nУсловие: "); CondExpr(sb, c, cp, p); sb.Append('.');
            switch (k)
            {
                case CondKind.Mass: case CondKind.Height: case CondKind.PlantEnergy: case CondKind.HeightGap:
                    sb.Append("\nМасса, высота и энергия дерева — снимок фазы 6 (пересчитывается раз за тик).");
                    break;
                case CondKind.CellEnergy:
                    sb.Append("\nЭнергия самой клетки на момент её хода: команды клеток, ходивших раньше в этом тике, уже учтены.");
                    break;
                case CondKind.Income:
                    sb.Append("\nПриход света клетки в этом тике, уже уменьшенный нехваткой воды.");
                    break;
                case CondKind.IsTree:
                    sb.Append("\nСтвол при истинном условии выполняет команду, а почка растёт по dirs: одна строка ведёт себя по-разному у ствола и у почки.");
                    break;
                case CondKind.Random:
                    sb.Append("\nБросок из общего ГСЧ мира: при том же RngSeed результат воспроизводится.");
                    break;
                case CondKind.Lean: case CondKind.DxCom: case CondKind.Margin:
                    sb.Append("\nCoM, перекос и запас — снимок фазы 6 (ветер учтён: сдвиг ∝ высоте дерева).");
                    break;
                case CondKind.WaterBalance:
                    sb.Append("\nSupply и Demand — баланс воды текущего тика (фаза 1). При выключенной воде оба равны 0.");
                    break;
            }
            if (!UsesParam(k)) sb.Append("\ncondParam для этого условия не используется.");
            sb.Append("\nИстинно: выполняется команда cmd. Ложно: Bud растёт по dirs этой строки, Tree ничего не делает.");
        }

        static void CondParamCell(StringBuilder sb, int c, int cp, SimParams p)
        {
            sb.Append("<b>condParam = ").Append(cp).Append("</b>\n");
            if (c == 0) { sb.Append("Не используется: условия нет."); return; }
            var k = CondTables.KindOf(c);
            switch (k)
            {
                case CondKind.Reserved: sb.Append("Не используется: условие зарезервировано (всегда ложно)."); break;
                case CondKind.CellH: sb.Append("Порог высоты клетки h: сравнение идёт с ").Append(cp).Append('.'); break;
                case CondKind.Mass: sb.Append("Эталон массы = condParam·MassFactor = ").Append(cp).Append('·').Append(p.MassFactor).Append(" = ").Append((long)cp * p.MassFactor).Append(" клеток."); break;
                case CondKind.Height: sb.Append("Порог высоты дерева: сравнение идёт с ").Append(cp).Append('.'); break;
                case CondKind.Life: sb.Append("Эталон остатка жизни = condParam·LifeFactor = ").Append(cp).Append('·').Append(p.LifeFactor).Append(" = ").Append((long)cp * p.LifeFactor).Append(" тиков (MaxAge = ").Append(p.MaxAge).Append(")."); break;
                case CondKind.PlantEnergy: sb.Append("Эталон энергии дерева = condParam·EnergyFactor = ").Append(cp).Append('·').Append(p.EnergyFactor).Append(" = ").Append((long)cp * p.EnergyFactor).Append('.'); break;
                case CondKind.HeightGap: sb.Append("Насколько клетка должна быть ниже верхушки дерева: условие истинно, если высота дерева − ").Append(cp).Append(" больше h клетки."); break;
                case CondKind.CellEnergy: sb.Append("Эталон энергии клетки = condParam·CellEnergyFactor = ").Append(cp).Append('·').Append(p.CellEnergyFactor).Append(" = ").Append((long)cp * p.CellEnergyFactor).Append('.'); break;
                case CondKind.Income: sb.Append("Порог прихода света клетки: сравнение идёт с ").Append(cp).Append(" (приход уже уменьшен нехваткой воды)."); break;
                case CondKind.IncomeUpkeep: sb.Append("Не используется: income сравнивается с Upkeep (").Append(p.Upkeep).Append(")."); break;
                case CondKind.Lit: sb.Append("Не используется: проверяется флаг «полный свет» клетки."); break;
                case CondKind.IsTree: sb.Append("Не используется: проверяется тип клетки."); break;
                case CondKind.Underground: sb.Append("Не используется: проверяется положение клетки."); break;
                case CondKind.Random: sb.Append("Вероятность истины = condParam/64 = ").Append(Num(cp * 100.0 / 64, "0.#")).Append("%."); break;
                case CondKind.DistDown: case CondKind.DistLeft: case CondKind.DistRight:
                    sb.Append("Порог расстояния: ").Append(cp).Append(" клеток. 0 — Ground вплотную; значение не больше SensorMax = ").Append(p.SensorMax).Append('.'); break;
                case CondKind.Neighbor: sb.Append("Не используется: проверяется состояние соседа."); break;
                case CondKind.Wind: sb.Append("Эталон ветра: (condParam − 31)/31 = ").Append(Num((cp - 31) / 31.0, "0.##")).Append(". Сравнивается round(31·Wind) с condParam − 31."); break;
                case CondKind.WaterQ: sb.Append("Эталон добавки воды: ").Append(cp).Append("/63 от WaterIncome (").Append(p.WaterIncome).Append("); 0 даёт 0, 63 даёт WaterIncome. Сравнивается round(63·вода/WaterIncome) в строке клетки."); break;
                case CondKind.WaterBalance: sb.Append("Эталон баланса воды: condParam − 31 = ").Append(cp - 31).Append(" (Supply − Demand, единиц воды за тик; минус — дереву не хватает воды)."); break;
                case CondKind.OwnCount: sb.Append("Порог числа своих соседей: сравнение идёт с ").Append(cp).Append(". Осмысленны значения 0–4."); break;
                default: sb.Append("Эталон: (condParam − 31)/2 = ").Append(Num((cp - 31) / 2.0, "0.#")).Append(" клеток (шаг 0,5)."); break;   // Lean, DxCom, Margin
            }
        }

        static void CmdCell(StringBuilder sb, byte[] d, int row, SimParams p)
        {
            int b = row * Genome.Cols, cmd = d[b + 6], cp = d[b + 7];
            sb.Append("<b>cmd = ").Append(cmd).Append(": "); CmdName(sb, cmd); sb.Append("</b>");
            if (cmd <= 15)
            {
                sb.Append("\nТолько Bud: рост по правилам роста, но направления берутся из строки ").Append(cmd).Append(", а не из этой: ");
                GrowList(sb, d, cmd);
                sb.Append(".\nЦена GrowCost·n = ").Append(p.GrowCost).Append("·n. Не хватает энергии — Bud копит. Расти некуда — клетка становится Tree. Tree эту команду не выполняет. cmdParam не используется.");
            }
            else if (cmd <= 19)
            {
                int a = p.TransferFactor * cp;
                sb.Append("\nПередать своему соседу ").Append(DirFrom[cmd - 16]).Append(" (той же дерева): a = min(TransferFactor·cmdParam, E) = min(")
                  .Append(p.TransferFactor).Append('·').Append(cp).Append(" = ").Append(a).Append(", E). У отдающей клетки E уменьшается на a, у соседа растёт на a. Чужим отдавать нельзя.");
            }
            else if (cmd == 20)
                sb.Append("\nКлетка пропускает свои действия следующие ").Append(cp).Append(" тиков (содержание платит, чужие команды передачи и забора принимает).");
            else if (cmd == 21)
                sb.Append("\nТолько Bud. Если E не меньше MinSeedEnergy (").Append(p.MinSeedEnergy).Append("), клетка отделяется и становится Seed со всей своей энергией, из сетки исчезает; иначе ничего. Геном Seed родительский, с вероятностью MutationChance (")
                  .Append(p.MutationChance.ToString("0.###", CultureInfo.InvariantCulture)).Append(") мутировавший. cmdParam не используется.");
            else if (cmd == 22)
                sb.Append("\nКлетка отдаёт floor(E·").Append(cp).Append("/63) энергии поровну своим соседним клеткам (целочисленно, остаток сгорает; если своих соседей нет, всё сгорает) и умирает.");
            else if (cmd <= 26)
            {
                int a = p.PullFactor * cp;
                sb.Append("\nЗабрать у своего соседа ").Append(DirFrom[cmd - 23]).Append(": a = min(PullFactor·cmdParam, E соседа) = min(")
                  .Append(p.PullFactor).Append('·').Append(cp).Append(" = ").Append(a).Append(", E соседа). У чужих клеток брать нельзя.");
            }
            else
                sb.Append("\nНет действия: клетка в этот тик ничего не делает и не растёт.");
            sb.Append("\nКоманда выполняется только когда условие строки истинно.");
        }

        static void CmdParamCell(StringBuilder sb, int cmd, int cp, SimParams p)
        {
            sb.Append("<b>cmdParam = ").Append(cp).Append("</b>\n");
            if (cmd <= 15) sb.Append("Не используется («расти по строке ").Append(cmd).Append("»).");
            else if (cmd <= 19) sb.Append("Размер передачи: до TransferFactor·cmdParam = ").Append(p.TransferFactor).Append('·').Append(cp).Append(" = ").Append(p.TransferFactor * cp).Append(" энергии.");
            else if (cmd == 20) sb.Append("Число тиков спячки: ").Append(cp).Append('.');
            else if (cmd == 21) sb.Append("Не используется («отбросить Seed»).");
            else if (cmd == 22) sb.Append("Доля энергии, отдаваемая соседям: ").Append(cp).Append("/63 (около ").Append(cp * 100 / 63).Append("%).");
            else if (cmd <= 26) sb.Append("Размер забора: до PullFactor·cmdParam = ").Append(p.PullFactor).Append('·').Append(cp).Append(" = ").Append(p.PullFactor * cp).Append(" энергии.");
            else sb.Append("Не используется (нет действия).");
        }

        // ---------- сводка строки ----------

        static void Summary(StringBuilder sb, byte[] d, int row, SimParams p)
        {
            int b = row * Genome.Cols, c = d[b + 4], cp = d[b + 5], cmd = d[b + 6], cmdP = d[b + 7];
            sb.Append("Строка ").Append(row).Append(": ");
            if (c == 0) { sb.Append("всегда "); CmdAction(sb, cmd, cmdP, d, p); sb.Append('.'); return; }
            if (CondTables.KindOf(c) == CondKind.Reserved) { sb.Append("условие всегда ложно, поэтому Bud растёт: "); GrowList(sb, d, row); sb.Append("; Tree ничего не делает."); return; }
            sb.Append("если "); CondExpr(sb, c, cp, p); sb.Append(", то "); CmdAction(sb, cmd, cmdP, d, p);
            sb.Append("; иначе Bud растёт: "); GrowList(sb, d, row); sb.Append(", а Tree ничего не делает.");
        }

        // ---------- общие куски ----------

        static void CondExpr(StringBuilder sb, int c, int p0, SimParams p)
        {
            var k = CondTables.KindOf(c);
            string op = Op[CondTables.OpOf(c)];
            switch (k)
            {
                case CondKind.Always: sb.Append("нет условия (всегда истинно)"); break;
                case CondKind.Reserved: sb.Append("зарезервировано (всегда ложно)"); break;
                case CondKind.CellH: sb.Append("высота клетки h ").Append(op).Append(' ').Append(p0); break;
                case CondKind.Mass: sb.Append("масса дерева ").Append(op).Append(' ').Append(p0).Append("·MassFactor(").Append(p.MassFactor).Append(") = ").Append((long)p0 * p.MassFactor); break;
                case CondKind.Height: sb.Append("высота дерева ").Append(op).Append(' ').Append(p0); break;
                case CondKind.Life: sb.Append("остаток жизни (MaxAge − age) ").Append(op).Append(' ').Append(p0).Append("·LifeFactor(").Append(p.LifeFactor).Append(") = ").Append((long)p0 * p.LifeFactor); break;
                case CondKind.PlantEnergy: sb.Append("энергия дерева ").Append(op).Append(' ').Append(p0).Append("·EnergyFactor(").Append(p.EnergyFactor).Append(") = ").Append((long)p0 * p.EnergyFactor); break;
                case CondKind.HeightGap: sb.Append("высота дерева − ").Append(p0).Append(" > h клетки"); break;
                case CondKind.CellEnergy: sb.Append("энергия клетки E ").Append(op).Append(' ').Append(p0).Append("·CellEnergyFactor(").Append(p.CellEnergyFactor).Append(") = ").Append((long)p0 * p.CellEnergyFactor); break;
                case CondKind.Income: sb.Append("приход света клетки income ").Append(op).Append(' ').Append(p0); break;
                case CondKind.IncomeUpkeep: sb.Append("приход света income < Upkeep (").Append(p.Upkeep).Append(')'); break;
                case CondKind.Lit: sb.Append("клетка полностью освещена (ничто сверху не затеняет)"); break;
                case CondKind.IsTree: sb.Append("клетка — Tree или Root (не почка)"); break;
                case CondKind.Underground: sb.Append("клетка под землёй (Root или Rootlet)"); break;
                case CondKind.Random: sb.Append("случайный бросок: истинно с вероятностью ").Append(p0).Append("/64"); break;
                case CondKind.DistDown: case CondKind.DistLeft: case CondKind.DistRight:
                    sb.Append("расстояние до Ground ").Append(SensorDir[(int)k - (int)CondKind.DistDown]).Append(' ').Append(op).Append(' ').Append(p0).Append(" клеток"); break;
                case CondKind.Neighbor: { int q = c - 28; sb.Append("сосед ").Append(DirFrom[q >> 2]).Append(" — ").Append(State[q & 3]); break; }
                case CondKind.Wind: sb.Append("ветер ").Append(op).Append(' ').Append(Num((p0 - 31) / 31.0, "0.##")); break;
                case CondKind.Lean: sb.Append("перекос lean ").Append(op).Append(' ').Append(Num((p0 - 31) / 2.0, "0.#")).Append(" клеток (плюс = вправо)"); break;
                case CondKind.DxCom: sb.Append("положение клетки относительно центра масс ").Append(op).Append(' ').Append(Num((p0 - 31) / 2.0, "0.#")).Append(" клеток (плюс = правее)"); break;
                case CondKind.Margin: sb.Append("запас устойчивости margin ").Append(op).Append(' ').Append(Num((p0 - 31) / 2.0, "0.#")).Append(" клеток (минус = дерево неустойчиво)"); break;
                case CondKind.WaterQ: sb.Append("добавка воды в строке клетки ").Append(op).Append(' ').Append(Num(p0 / 63.0 * p.WaterIncome, "0.##"))
                    .Append(" (").Append(p0).Append("/63·WaterIncome(").Append(p.WaterIncome).Append("))"); break;
                case CondKind.WaterBalance: sb.Append("водный баланс дерева (Supply − Demand) ").Append(op).Append(' ').Append(p0 - 31).Append(" (минус = воды не хватает)"); break;
                case CondKind.OwnCount: sb.Append("число своих соседей ").Append(op).Append(' ').Append(p0); break;
            }
        }

        static void CmdName(StringBuilder sb, int c)
        {
            if (c <= 15) sb.Append("расти по строке ").Append(c);
            else if (c <= 19) sb.Append("передать энергию ").Append(DirWord[c - 16]);
            else if (c == 20) sb.Append("спячка");
            else if (c == 21) sb.Append("отбросить Seed");
            else if (c == 22) sb.Append("умереть");
            else if (c <= 26) sb.Append("забрать энергию ").Append(DirFrom[c - 23]);
            else sb.Append("нет действия");
        }

        static void CmdAction(StringBuilder sb, int cmd, int cp, byte[] d, SimParams p)
        {
            if (cmd <= 15) { sb.Append("(только Bud) расти по строке ").Append(cmd).Append(" ("); GrowList(sb, d, cmd); sb.Append(')'); }
            else if (cmd <= 19) sb.Append("передать энергию ").Append(DirWord[cmd - 16]).Append(" (до ").Append(p.TransferFactor * cp).Append(')');
            else if (cmd == 20) sb.Append("спячка на ").Append(cp).Append(" тиков");
            else if (cmd == 21) sb.Append("(только Bud) отбросить Seed, если E не меньше ").Append(p.MinSeedEnergy);
            else if (cmd == 22) sb.Append("умереть, отдав соседям долю ").Append(cp).Append("/63 энергии");
            else if (cmd <= 26) sb.Append("забрать энергию ").Append(DirFrom[cmd - 23]).Append(" (до ").Append(p.PullFactor * cp).Append(')');
            else sb.Append("нет действия");
        }

        /// «вверх: ген 5, влево: ген 2» или «расти некуда (Bud станет Tree)».
        static void GrowList(StringBuilder sb, byte[] d, int row)
        {
            int b = row * Genome.Cols; bool any = false;
            for (int i = 0; i < 4; i++)
            {
                if (d[b + i] > 15) continue;
                if (any) sb.Append(", ");
                sb.Append(DirWord[i]).Append(": ген ").Append(d[b + i]);
                any = true;
            }
            if (!any) sb.Append("расти некуда (Bud станет Tree)");
        }

        static int GrowCount(byte[] d, int row)
        {
            int n = 0, b = row * Genome.Cols;
            for (int i = 0; i < 4; i++) if (d[b + i] <= 15) n++;
            return n;
        }

        static void MaskText(StringBuilder sb, int mask)
        {
            bool any = false;
            for (int i = 0; i < 4; i++)
                if (((mask >> i) & 1) != 0) { if (any) sb.Append(", "); sb.Append(DirWord[i]); any = true; }
        }

        static void ToCell(StringBuilder sb, byte[] d, int row)
        {
            int b = row * Genome.Cols, v = d[b + Genome.ToCol], m = Genome.ToMask[v], rate = d[b + Genome.RateCol];
            sb.Append("<b>to = ").Append(v);
            if (m == 0) { sb.Append(": энергия никому не передаётся</b>\nПередача отключена, rate не используется."); return; }
            sb.Append(": передавать (");
            MaskText(sb, m);
            sb.Append(")</b>\nКаждый тик (фаза 2b) клетка отдаёт rate = ").Append(rate)
              .Append(" энергии поровну своим существующим соседям в этих направлениях. Если соседа нет, его доля достаётся остальным; если соседей нет совсем, ничего не происходит.");
        }

        static void RateCell(StringBuilder sb, byte[] d, int row)
        {
            int b = row * Genome.Cols, m = Genome.ToMask[d[b + Genome.ToCol]], rate = d[b + Genome.RateCol];
            sb.Append("<b>rate = ").Append(rate).Append("</b>\n");
            if (m == 0) { sb.Append("Не используется: to = 0, передача отключена."); return; }
            sb.Append("Отдаётся за тик всего: при 1 соседе ").Append(rate).Append(", при 2 по ").Append(rate / 2)
              .Append(", при 3 по ").Append(rate / 3).Append(", при 4 по ").Append(rate / 4)
              .Append(" (остаток у клетки). Если энергии мало, клетка отдаёт меньше: не больше, чем у неё сверх содержания на следующий тик (Upkeep, у корней RootUpkeep). От передачи она не умирает.");
        }

        static void TransferLine(StringBuilder sb, byte[] d, int row)
        {
            int b = row * Genome.Cols, m = Genome.ToMask[d[b + Genome.ToCol]], rate = d[b + Genome.RateCol];
            sb.Append("\nПередача: ");
            if (m == 0 || rate == 0) { sb.Append("нет."); return; }
            sb.Append("каждый тик ").Append(rate).Append(" поровну соседям (");
            MaskText(sb, m);
            sb.Append(").");
        }

        static string Num(double v, string f) { return v.ToString(f, CultureInfo.InvariantCulture); }

        /// Условия, где condParam участвует.
        static bool UsesParam(CondKind k)
        {
            switch (k)
            {
                case CondKind.Always: case CondKind.IncomeUpkeep: case CondKind.Lit: case CondKind.IsTree:
                case CondKind.Underground: case CondKind.Neighbor: case CondKind.Reserved:
                    return false;
                default: return true;
            }
        }
    }
}