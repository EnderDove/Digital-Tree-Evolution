namespace DigitalTrees.View
{
    /// Режимы просмотра мира (вкладка «Режимы просмотра»). Normal = 0, остальные идут в порядке кнопок и массива иконок
    /// (иконка режима m лежит в icons[(int)m − 1]).
    public enum ViewMode
    {
        Normal = 0, Energy, EnergyDelta, Deaths, LightLevel, LightAtten, SoilWater, RootWater, Gene, Age, Sleep, Stability, Flat
    }

    public static class ViewModeInfo
    {
        public const int Count = 13;

        public static string Title(ViewMode m)
        {
            switch (m)
            {
                case ViewMode.Energy: return "Энергия клетки E";
                case ViewMode.EnergyDelta: return "Изменение энергии за тик";
                case ViewMode.Deaths: return "Тепловая карта смертей";
                case ViewMode.LightLevel: return "Свет по уровню (без затенения)";
                case ViewMode.LightAtten: return "Аттенюация света L";
                case ViewMode.SoilWater: return "Вода в земле";
                case ViewMode.RootWater: return "Вода корня";
                case ViewMode.Gene: return "Активный ген g";
                case ViewMode.Age: return "Возраст клетки";
                case ViewMode.Sleep: return "Счётчик сна";
                case ViewMode.Stability: return "Устойчивость";
                case ViewMode.Flat: return "Плоский фон";
                default: return "Обычный вид";
            }
        }

        public static string Description(ViewMode m, int deathWindow)
        {
            switch (m)
            {
                case ViewMode.Energy:
                    return "Энергия E каждой клетки. Шкала от 0 до удвоенной сглаженной средней энергии клетки, поэтому цвета не скачут от кадра к кадру. Земля, воздух и Seed приглушены.";
                case ViewMode.EnergyDelta:
                    return "Что клетка делала в последний тик. Зелёный: свет перекрывает содержание. Красный: содержание больше прихода. Синий: получила энергию (передача, забор). Оранжевый: отдала или потратила (передача, рост). Яркость показывает величину. Серые: новорождённые. Пока режим включён, симуляция делает снимок энергий в каждом тике.";
                case ViewMode.Deaths:
                    return "Сколько клеток погибло в этой позиции за последние ≈" + deathWindow + " тиков (счётчик с затуханием). Считаются голод, передача, команда «умереть», облом и отваливание. Конец жизни и отделение Seed не считаются. Рисуется поверх обычной картинки.";
                case ViewMode.LightLevel:
                    return "Уровень света по высоте без затенения: level(y) × LightMax. Окрашен воздух, земля нет; растения нарисованы поверх.";
                case ViewMode.LightAtten:
                    return "Значение света L на входе в клетку растения (до её собственного уменьшения): от 0 до LightMax. Видно, кто кого затеняет и как глубоко свет проходит в крону. Воздух показан уровнем света, приглушённо.";
                case ViewMode.SoilWater:
                    return "Вода в земле по строкам: WaterRate[y] от 0 до WaterIncome. Растения нарисованы поверх.";
                case ViewMode.RootWater:
                    return "Сколько воды даёт клетка корня: WaterRate[y] или уплотнённое значение (× RootCrowdFactor), если корень стоит в середине ряда из трёх и более корней. Окрашены только Root и Rootlet, остальное приглушено.";
                case ViewMode.Gene:
                    return "Активный ген g (0–15) каждой клетки: специализация частей растения. 16 различимых цветов, см. легенду.";
                case ViewMode.Age:
                    return "Возраст клетки: тики с её рождения, от 0 до MaxAge. Это не возраст дерева.";
                case ViewMode.Sleep:
                    return "Сколько тиков клетке осталось спать (1–63). Неспящие клетки приглушены.";
                case ViewMode.Stability:
                    return "Запас устойчивости дерева (margin): зелёный — запас большой, красный — на границе. Пурпурные клетки сломались бы в этом тике. Корни не участвуют. Без устойчивости (StabilityEnabled выкл) всё приглушено.";
                case ViewMode.Flat:
                    return "Базовый вид без градиентов: земля и воздух одним цветом, растения поверх. Для сравнения и как самый дешёвый по отрисовке.";
                default:
                    return "Обычный вид: небо и земля с плавным градиентом (земля с шумом), ствол цвета растения, почка светлее, корни коричневые, Seed жёлтые.";
            }
        }

        /// Режимы, где данные рисуются на клетках растений, а мир вокруг и Seed приглушаются.
        public static bool IsDataMode(ViewMode m)
        {
            switch (m)
            {
                case ViewMode.Energy: case ViewMode.EnergyDelta: case ViewMode.RootWater: case ViewMode.Gene:
                case ViewMode.Age: case ViewMode.Sleep: case ViewMode.Stability:
                    return true;
                default: return false;
            }
        }
    }
}