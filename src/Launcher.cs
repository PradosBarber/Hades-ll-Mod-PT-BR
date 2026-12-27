using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace HadesIIModLauncher
{
    // 可读写“数值文本”的控件统一接口（数值输入框 / 选择型循环控件）
    public interface IValueField
    {
        string ValueText { get; set; }
        event EventHandler ValueChanged;
        void SetActive(bool active);
    }

    public class ModItem
    {
        public string Key;
        public string Label;
        public string Group;      // 板块键：num/bool/surv/god/res/reroll
        public string Tab;        // 页签键：combat/boon/res
        public bool Numeric;      // true = 数值/选择（走 Value 控件）
        public bool OnByDefault;  // 初始勾选状态
        public bool Choice;       // true = 选择型（点击循环切换，ValueText 为选项序号）
        public string[] Choices;  // 选择型选项文案
        public string Default;    // 数值默认值（字符串，InvariantCulture）
        public bool Integer;      // 只允许整数
        public bool LiveResource; // true = Detalhes dos recursos项（无左侧开关，实时显示游戏背包数量，输入即直接设值）
        public double Min, Max;
        public ToggleSwitch Check;
        public IValueField Value;

        // 数值项
        public ModItem(string tab, string group, string key, string label, string def, bool integer, double min, double max)
            : this(tab, group, key, label, def, integer, min, max, true) { }

        public ModItem(string tab, string group, string key, string label, string def, bool integer, double min, double max, bool onByDefault)
        {
            Tab = tab; Group = group; Key = key; Label = label; Numeric = true; OnByDefault = onByDefault;
            Default = def; Integer = integer; Min = min; Max = max;
            LiveResource = (tab == "reslist");
        }

        // 开关项
        public ModItem(string tab, string group, string key, string label, bool onByDefault)
        {
            Tab = tab; Group = group; Key = key; Label = label; Numeric = false; OnByDefault = onByDefault;
        }

        // 选择型项（值为选项序号 0..N-1）
        public ModItem(string tab, string group, string key, string label, string[] choices, string def)
        {
            Tab = tab; Group = group; Key = key; Label = label; Numeric = true; OnByDefault = true;
            Choice = true; Choices = choices; Default = def; Integer = true; Min = 0; Max = choices.Length - 1;
        }
    }

    static class Program
    {
        public const string AppName = "Hades II · Inicializador de MODs Personalizados do Xiaoyu";

        public static string ExeDir;
        public static string GameRoot;
        public static string ScriptsDir;
        public static string ModdedDir;
        public static string VanillaDir;
        public static string CfgPath;
        public static string BgPath;
        public static string HeroPath;

        // 页签：combat=Combate e sobrevivência / boon=Bênçãos e deuses / res=Recursos e reescolhas
        // 板块：num / surv / bool / god / res / reroll
        // 规则：默认值均为原版等价；新增开关一律默认Fechar（OnByDefault=false），初始值 = 原版效果
        private static readonly string[] GodChoices = { "Não especificar", "Zeus", "Poseidon", "Deméter", "Apolo", "Afrodite", "Hefesto", "Hera", "Héstia", "Ares" };
        public static readonly string[] FillModeChoices = { "Não completar", "Completar com melhorias existentes", "Completar com bênçãos de outros deuses", "Outros deuses + NPCs", "Preencher tudo (incluindo moedas)" };

        public static readonly List<ModItem> Items = new List<ModItem>
        {
            // ---- 页签1 Combate e sobrevivência · Atributos（默认值均为原版等价） ----
            new ModItem("combat", "num", "damageX4",        "Multiplicador de dano do jogador",    "1",   false, 1, 100),
            new ModItem("combat", "num", "moveSpeed",       "Multiplicador de movimento/esquiva",   "1",   false, 1, 10),
            new ModItem("combat", "num", "attackSpeed",     "Multiplicador de velocidade de ataque",    "1",   false, 1, 10),
            new ModItem("combat", "num", "firstLevel50",    "Nível das bênçãos recebidas pela primeira vez",    "1",   true, 1, 99),
            new ModItem("combat", "num", "choices20",       "Quantidade de bênçãos exibidas (3–10)",  "3",   true, 3, 10),
            new ModItem("combat", "num", "pickAll",         "Escolha 1 bênção e receba N",        "1",   true, 1, 20),
            new ModItem("combat", "num", "startHammers",    "Martelos concedidos no início",      "0",   true, 0, 10),
            new ModItem("combat", "num", "upgradeFill",     "Nível das bênçãos usadas para completar opções",    "1",   true, 1, 99),
            new ModItem("combat", "num", "pomPlus4",        "Níveis de melhoria da Romã",        "1",   true, 1, 99),
            new ModItem("combat", "num", "keepsakeX8",      "Multiplicador de evolução das lembranças",        "1",   true, 1, 99),
            new ModItem("combat", "num", "duoLevelBonus3",  "Bônus de nível das bênçãos duplas",    "0",   true, 0, 99),
            new ModItem("combat", "num", "consumable4",     "Nível de melhoria aleatória",    "1",   true, 1, 99),
            new ModItem("combat", "num", "gameSpeed",       "Velocidade do jogo (aceleração global do tempo)", "1", false, 0.2, 3),
            // ---- 页签1 Combate e sobrevivência · Sobrevivência e combate（默认Fechar）----
            new ModItem("combat", "surv", "godMode",        "Modo invencível / ignorar dano", false),
            new ModItem("combat", "surv", "infMana",        "Magia ilimitada",              false),
            new ModItem("combat", "surv", "crit100",        "100% de chance de crítico",           false),
            // ---- 页签2 Bênçãos e deuses · Bênçãos e mecânicas（默认开）----
            new ModItem("boon", "bool", "heroicBoon",       "Forçar bênçãos de raridade Heroica", false),
            new ModItem("boon", "bool", "unownedFirst",     "Priorizar bênçãos ainda não obtidas", false),
            new ModItem("boon", "bool", "duoPriority",      "Priorizar bênçãos duplas", false),
            new ModItem("boon", "bool", "fillMode",         "Método para completar bênçãos",   FillModeChoices, "0"),
            // ---- 页签2 Bênçãos e deuses · 神明祈愿 / 神池屏蔽（默认Fechar）----
            new ModItem("boon", "god", "wishGod",           "Deus desejado (somente esse deus)", GodChoices, "0"),
            new ModItem("boon", "god", "banZeus",           "Bloquear ·Zeus",       false),
            new ModItem("boon", "god", "banPoseidon",       "Bloquear ·Poseidon",     false),
            new ModItem("boon", "god", "banDemeter",        "Bloquear ·Deméter",   false),
            new ModItem("boon", "god", "banApollo",         "Bloquear ·Apolo",     false),
            new ModItem("boon", "god", "banAphrodite",      "Bloquear ·Afrodite", false),
            new ModItem("boon", "god", "banHephaestus",     "Bloquear ·Hefesto", false),
            new ModItem("boon", "god", "banHera",           "Bloquear ·Hera",       false),
            new ModItem("boon", "god", "banHestia",         "Bloquear ·Héstia",   false),
            new ModItem("boon", "god", "banAres",           "Bloquear ·Ares",     false),
            // ---- 页签3 Recursos e reescolhas · Controle de recursos ----
            new ModItem("res",  "res",  "resourceX3",       "Multiplicador de obtenção de recursos (não afeta valores definidos manualmente)", "1", false, 1, 100),
            new ModItem("res",  "res",  "moneyAdd",         "Ouro +N (aumentar o valor concede a diferença)", "0",   true, 0, 999999),
            new ModItem("res",  "res",  "freeBuy",          "Tudo grátis (lojas e melhorias)", false),
            // ---- 页签3 Recursos e reescolhas · 命运骰子 / 重选 ----
            new ModItem("res",  "reroll", "rerollBonus",    "Dados extras no início da partida",      "0",   true, 0, 99),
            new ModItem("res",  "reroll", "rerollFree",     "Reescolhas ilimitadas (sem gastar dados)", false),
            new ModItem("res",  "reroll", "hammerReroll",   "Permitir reescolher martelos (custa 1 dado)", false),
            // ---- v1.6 页签1 Combate e sobrevivência · Atributos dos inimigos（默认 = 原版效果）----
            new ModItem("combat", "enemy", "enemyDamage",   "Multiplicador de dano dos inimigos",         "1",   false, 0.1, 100),
            new ModItem("combat", "enemy", "enemyHp",       "Multiplicador de vida dos inimigos",         "1",   false, 0.1, 100),
            new ModItem("combat", "enemy", "enemySpeed",    "Multiplicador de ataque/movimento dos inimigos",    "1",   false, 0.1, 10),
            new ModItem("combat", "enemy", "oneHitKill",    "Morte com um golpe (ataques do jogador)", false),
            // ---- v1.6 页签3 Recursos e reescolhas · 资源反向操作 / 一键全解锁 ----
            new ModItem("res",  "res",  "unlockAll",        "Desbloquear tudo (aspectos, visuais, músicas e profecias)", false),
            // ---- 页签2 Bênçãos e deuses · Selecionar bênçãos desejadas（0=未指定，点面板右上「查看祝福编号表”可浏览/一键填入）----
            new ModItem("boon", "wish", "wishTrait1",       "Bênção desejada 1",   "0",   true, 0, 131),
            new ModItem("boon", "wish", "wishTrait2",       "Bênção desejada 2",   "0",   true, 0, 131),
            new ModItem("boon", "wish", "wishTrait3",       "Bênção desejada 3",   "0",   true, 0, 131),
            new ModItem("boon", "wish", "wishTrait4",       "Bênção desejada 4",   "0",   true, 0, 131),
            new ModItem("boon", "wish", "wishTrait5",       "Bênção desejada 5",   "0",   true, 0, 131),
            // ---- v1.6 页签1 Combate e sobrevivência · 本局伤害统计（默认Fechar）----
            new ModItem("combat", "surv", "dpsHud",         "HUD de estatísticas de dano em tempo real",     false),
            // ---- v1.7 页签3 Recursos e reescolhas · 营地与养成（默认Fechar）----
            new ModItem("res", "camp", "infGrasp",          "Afinidade ilimitada (libera as 25 cartas Arcanas)", false),
            new ModItem("res", "camp", "instantGarden",     "Cultivo instantâneo (plantou, colheu)", false),
            new ModItem("res", "camp", "instantDelivery",   "Pedidos e caldeirão instantâneos (sem espera)", false),
            new ModItem("res", "camp", "autoFish",          "Pesca automática (captura garantida ao tocar)", false),
            new ModItem("reslist", "rl_cur", "resSet_Money", "Ouro", "0", true, 0, 999999, false),
            new ModItem("reslist", "rl_cur", "resSet_CosmeticsPoints", "Prestígio", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_DreamPoints", "Estrelas brilhantes", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_TrashPoints", "Sucata", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_MetaCardPointsCommon", "Cinzas", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_MemPointsCommon", "Psique", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_MetaCurrency", "Ossos", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_SeedMystery", "Semente misteriosa", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantFMoly", "Moly", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantFNightshadeSeed", "Semente de beladona", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantFNightshade", "Beladona", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreFSilver", "Prata", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishFCommon", "Peixe rancoroso", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishFRare", "Peixe espectral", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishFLegendary", "Peixe das almas", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_MetaFabric", "Fio do destino", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_gift", "resSet_GiftPoints", "Néctar", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_gift", "resSet_GiftPointsRare", "Sais de banho", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_gift", "resSet_GiftPointsEpic", "Isca dupla", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_gift", "resSet_SuperGiftPoints", "Ambrosia", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerFBoss", "Cinzas ardentes", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantNMoss", "Musgo", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantNGarlicSeed", "Dente de alho", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantNGarlic", "Alho", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreNBronze", "Bronze", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishNCommon", "Peixe ribeye", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishNRare", "Enguia fúnebre", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishNLegendary", "Tubarão devorador", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerNBoss", "Lã", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantGLotus", "Lótus", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantGCattailSeed", "Semente de taboa", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantGCattail", "Taboa", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreGLime", "Calcário", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishGCommon", "Quitão", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishGRare", "Peixe-nariz-de-canal", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishGLegendary", "Peixe de barbatana oculta", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerGBoss", "Pérola", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantHMyrtle", "Murta", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantHWheatSeed", "Semente de trigo", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantHWheat", "Trigo", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreHGlassrock", "Obsidiana", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishHCommon", "Peixe soluçante", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishHRare", "Peixe agonizante", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishHLegendary", "Cavalo-marinho lacrimoso", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerHBoss", "Lágrima", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantODriftwood", "Madeira flutuante", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantOMandrakeSeed", "Semente de mandrágora", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantOMandrake", "Mandrágora", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreOIron", "Ferro", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishOCommon", "Camarão", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishORare", "Caranguejo-eremita", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishOLegendary", "Lula", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerOBoss", "Maçã dourada", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantPIris", "Íris", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantPOliveSeed", "Ramo de oliveira", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantPOlive", "Azeitona", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OrePAdamant", "Adamante", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishPCommon", "Caranguejo-colunar", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishPRare", "Tartaruga-coroada", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishPLegendary", "Peixe-estrela", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerPBoss", "Pena", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantIShaderot", "Erva-sombra", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantIPoppySeed", "Semente de papoula", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantIPoppy", "Papoula", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreIMarble", "Mármore", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishICommon", "Peixe-relâmpago", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishIRare", "Peixe-dourado", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishILegendary", "Peixe primordial", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerIBoss", "Areia do caos", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantQFang", "Presa", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantQSnakereedSeed", "Plâncton", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantQSnakereed", "Cana-serpente", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreQScales", "Escama de serpente", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishQCommon", "Lampreia", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishQRare", "Garganta da tempestade", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishQLegendary", "Peixe quimera", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_boss", "resSet_MixerQBoss", "Olho do vazio", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_ore", "resSet_OreChaosProtoplasm", "Essência do Caos", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_seed", "resSet_PlantChaosThalamusSeed", "Semente primordial", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_plant", "resSet_PlantChaosThalamus", "Broto do Caos", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishChaosCommon", "Peixe-mati", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishChaosRare", "Água-viva ancestral", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_fish", "resSet_FishChaosLegendary", "Raia do vazio", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_CharonPoints", "Créditos de Óbolo", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_FamiliarPoints", "Tesouro da bruxa", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_CardUpgradePoints", "Poeira lunar", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_Mixer5Common", "Poeira estelar", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_Mixer6Common", "Trevas", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_IcarusPoints", "Elixir espiritual", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_MedeaPoints", "Vapor lacrimal", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_HypnosPoints", "Névoa dos sonhos", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_DeathAreaPoints", "Fuligem do Submundo", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_MixerShadow", "Sombra", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_WeaponPointsRare", "Pesadelo", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_GemPoints", "Gemas", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_HadesSpearPoints", "Gigaros", "0", true, 0, 99999, false),
            new ModItem("reslist", "rl_cur", "resSet_MixerMythic", "Entropia", "0", true, 0, 99999, false),
        };

        public const string MarkBegin = "-- ==== EXTERNAL_MOD_CONFIG_BEGIN ====";
        public const string MarkEnd = "-- ==== EXTERNAL_MOD_CONFIG_END ====";

        [STAThread]
        static void Main()
        {
            ExeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            ModdedDir = Path.Combine(ExeDir, @"data\modded");
            VanillaDir = Path.Combine(ExeDir, @"backups\vanilla");
            CfgPath = Path.Combine(ExeDir, "launcher.cfg");
            BgPath = Path.Combine(ExeDir, @"data\bg.jpg");
            HeroPath = Path.Combine(ExeDir, @"data\hero.jpg");

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!LoadGamePath()) return;
            Application.Run(new MainForm());
        }

        // ===== Caminho personalizado do jogo =====
        public static string GameExe;

        private static string GamePathFile
        {
            get { return Path.Combine(ExeDir, "gamepath.txt"); }
        }

        // Ordem: caminho salvo -> pasta acima do launcher (padrão antigo) -> perguntar
        private static bool LoadGamePath()
        {
            try
            {
                if (File.Exists(GamePathFile) && SetGameExe(File.ReadAllText(GamePathFile, Encoding.UTF8).Trim()))
                    return true;
            }
            catch { }
            if (SetGameExe(Path.Combine(ExeDir, @"..\Release\Hades2.exe"))) return true;
            return ChooseGameExe(null);
        }

        private static bool SetGameExe(string exe)
        {
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return false;
                exe = Path.GetFullPath(exe);
                if (!string.Equals(Path.GetFileName(exe), "Hades2.exe", StringComparison.OrdinalIgnoreCase)) return false;
                DirectoryInfo root = Directory.GetParent(Path.GetDirectoryName(exe));
                if (root == null) return false;
                string scripts = Path.Combine(root.FullName, @"Content\Scripts");
                if (!Directory.Exists(scripts)) return false;
                GameExe = exe;
                GameRoot = root.FullName;
                ScriptsDir = scripts;
                InvalidateModdedCache();
                return true;
            }
            catch { return false; }
        }

        public static bool ChooseGameExe(IWin32Window owner)
        {
            while (true)
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = "Selecione o Hades2.exe (dentro da pasta Release do jogo)";
                    dlg.Filter = "Hades2.exe|Hades2.exe";
                    dlg.CheckFileExists = true;
                    if (dlg.ShowDialog(owner) != DialogResult.OK) return false;
                    if (SetGameExe(dlg.FileName))
                    {
                        try { File.WriteAllText(GamePathFile, GameExe, new UTF8Encoding(false)); }
                        catch (Exception ex) { MessageBox.Show(owner, "Não foi possível salvar o caminho: " + ex.Message, AppName); }
                        return true;
                    }
                }
                MessageBox.Show(owner, "Pasta inválida. O Hades2.exe precisa estar em Release, ao lado da pasta Content\\Scripts.", AppName);
            }
        }

        // MODLive.lua fica junto do launcher e também dentro do jogo (onde o mod espera encontrá-lo)
        public static string[] LiveConfigPaths()
        {
            string local = Path.Combine(ExeDir, "MODLive.lua");
            string inGame = Path.Combine(GameRoot, @"HadesModLauncher\MODLive.lua");
            if (string.Equals(local, inGame, StringComparison.OrdinalIgnoreCase)) return new string[] { local };
            return new string[] { local, inGame };
        }

        public static bool IsGameRunning()
        {
            return Process.GetProcessesByName("Hades2").Length > 0;
        }

        // 原版脚本备份存于本机 backups\vanilla（发布包不再分发原版 Lua）：
        // 首次应用前从玩家自己的 Content\Scripts 备份；若本地存在旧版 data\vanilla 备份则自动迁移补齐。
        public static void EnsureVanillaBackup()
        {
            if (!Directory.Exists(ModdedDir) || !Directory.Exists(ScriptsDir)) return;
            Directory.CreateDirectory(VanillaDir);
            string legacyDir = Path.Combine(ExeDir, @"data\vanilla");
            if (Directory.Exists(legacyDir))
            {
                foreach (var f in Directory.GetFiles(legacyDir, "*.lua"))
                {
                    string dstLegacy = Path.Combine(VanillaDir, Path.GetFileName(f));
                    if (!File.Exists(dstLegacy)) File.Copy(f, dstLegacy, false);
                }
            }
            foreach (var f in Directory.GetFiles(ModdedDir, "*.lua"))
            {
                string name = Path.GetFileName(f);
                string dst = Path.Combine(VanillaDir, name);
                if (File.Exists(dst)) continue;
                string cur = Path.Combine(ScriptsDir, name);
                if (!File.Exists(cur)) continue;
                if (string.Equals(name, "Main.lua", StringComparison.OrdinalIgnoreCase) &&
                    File.ReadAllText(cur, Encoding.UTF8).IndexOf(MarkBegin, StringComparison.Ordinal) >= 0)
                    continue;
                File.Copy(cur, dst, false);
            }
        }

        private static bool _moddedCache;
        private static DateTime _moddedCacheTime = DateTime.MinValue;
        public static void InvalidateModdedCache() { _moddedCacheTime = DateTime.MinValue; }

        public static bool IsModdedInstalled()
        {
            if ((DateTime.UtcNow - _moddedCacheTime).TotalSeconds < 3.0) return _moddedCache;
            string main = Path.Combine(ScriptsDir, "Main.lua");
            bool res = false;
            try { res = File.Exists(main) && File.ReadAllText(main, Encoding.UTF8).Contains("EXTERNAL_MOD_CONFIG_BEGIN"); }
            catch { res = false; }
            _moddedCache = res;
            _moddedCacheTime = DateTime.UtcNow;
            return res;
        }

        public static string FormatNumber(double v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }

    // ===================== 进程注入加速（游戏速度） =====================
    // 原理：把 Hades2.exe / SDL2.dll 导入表里的计时函数（QueryPerformanceCounter、
    // GetTickCount64、GetTickCount、timeGetTime）改指向游戏内存里的手写桩。
    // 桩把“真实流逝”乘上倍率累加成“虚拟时间”返回，游戏内部所有基于计时器的
    // 逻辑（动画、AI、冷却、移动）就整体加速；倍率随时改写、不需要重启游戏。
    // 两个模块都编译时Fechar了 CFG，且不启用 CET，因此直接改导入表安全。
    static class SpeedHack
    {
        // 导入表槽位（ILT/IAT RVA，基于当前游戏版本；运行时还会校验原指针是否
        // 指向系统模块，对不上就不改，避免游戏更新后改错地方导致崩溃）
        const int RvaHadesQpc = 0x4B1538;
        const int RvaHadesGtc64 = 0x4B14D8;
        const int RvaHadesTgt = 0x4B1B30;
        const int RvaSdlQpc = 0x105348;
        const int RvaSdlGtc32 = 0x105370;

        // 共享数据区布局（相对缓冲区起点）
        const int OffLock = 0x00, OffSpeed = 0x08;
        const int OffLastQpc = 0x10, OffVirtQpc = 0x18;
        const int OffLastG64 = 0x20, OffVirtG64 = 0x28;
        const int OffLastG32 = 0x30, OffVirtG32 = 0x38;
        const int OffLastTgt = 0x40, OffVirtTgt = 0x48;
        const int OffRealQpc = 0x50, OffRealG64 = 0x58, OffRealG32 = 0x60, OffRealTgt = 0x68;

        const int ProtoReadWrite = 0x04, ProtoReadOnly = 0x02;
        const uint MemCommitReserve = 0x3000, PageExecuteReadWrite = 0x40;

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr addr, UIntPtr size, uint type, uint protect);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr written);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr read);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);
        [DllImport("psapi.dll", SetLastError = true)] static extern bool EnumProcessModulesEx(IntPtr h, [Out] IntPtr[] mods, uint cb, out uint needed, uint filter);
        [DllImport("psapi.dll", CharSet = CharSet.Unicode)] static extern uint GetModuleFileNameEx(IntPtr h, IntPtr mod, StringBuilder name, uint size);
        [DllImport("psapi.dll", SetLastError = true)] static extern bool GetModuleInformation(IntPtr h, IntPtr mod, out ModuleInfo info, uint cb);
        [DllImport("kernel32.dll")] static extern bool QueryPerformanceCounter(out long v);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [DllImport("kernel32.dll")] static extern uint GetTickCount();
        [DllImport("winmm.dll")] static extern uint timeGetTime();

        [StructLayout(LayoutKind.Sequential)]
        struct ModuleInfo
        {
            public IntPtr Base;
            public uint Size;
            public IntPtr Entry;
        }

        class LoadedModule
        {
            public IntPtr Base;
            public uint Size;
            public string Name;
        }

        static int _pid;
        static IntPtr _hProc = IntPtr.Zero;
        static IntPtr _speedAddr = IntPtr.Zero;

        // 游戏在用启动器启动后由状态定时器调用；游戏重启会自动重挂。
        // 返回 false 仅表示“要加速但挂接失败”（通常是权限或游戏版本变化）。
        public static bool ApplyToGame(double speed)
        {
            try
            {
                if (speed < 0.05) speed = 1.0;
                var procs = Process.GetProcessesByName("Hades2");
                if (procs.Length == 0)
                {
                    Detach();
                    return true;
                }
                int pid = procs[0].Id;
                if (_pid != pid || _hProc == IntPtr.Zero)
                {
                    Detach();
                    if (speed == 1.0) return true;   // 原速不注入，等需要时再挂
                    if (!Attach(pid)) return false;
                }
                if (_speedAddr != IntPtr.Zero)
                {
                    UIntPtr written;
                    WriteProcessMemory(_hProc, _speedAddr, BitConverter.GetBytes(speed), new UIntPtr(8), out written);
                }
                return true;
            }
            catch { return false; }
        }

        static void Detach()
        {
            if (_hProc != IntPtr.Zero)
            {
                try { CloseHandle(_hProc); } catch { }
            }
            _hProc = IntPtr.Zero;
            _pid = 0;
            _speedAddr = IntPtr.Zero;
        }

        static bool Attach(int pid)
        {
            // PROCESS_VM_OPERATION|VM_WRITE|VM_READ|QUERY_INFORMATION
            IntPtr h = OpenProcess(0x0008 | 0x0010 | 0x0020 | 0x0400, false, pid);
            if (h == IntPtr.Zero) return false;

            var mods = EnumModules(h);
            LoadedModule hades = FindModule(mods, "Hades2.exe");
            LoadedModule sdl = FindModule(mods, "SDL2.dll");
            if (hades == null) { CloseHandle(h); return false; }

            IntPtr qpcSlot = Add(hades.Base, RvaHadesQpc);
            IntPtr g64Slot = Add(hades.Base, RvaHadesGtc64);
            IntPtr tgtSlot = Add(hades.Base, RvaHadesTgt);
            IntPtr sdlQpcSlot = sdl != null ? Add(sdl.Base, RvaSdlQpc) : IntPtr.Zero;
            IntPtr g32Slot = sdl != null ? Add(sdl.Base, RvaSdlGtc32) : IntPtr.Zero;

            IntPtr realQpc = ReadPtr(h, qpcSlot);
            IntPtr realG64 = ReadPtr(h, g64Slot);
            IntPtr realG32 = g32Slot != IntPtr.Zero ? ReadPtr(h, g32Slot) : IntPtr.Zero;
            IntPtr realTgt = ReadPtr(h, tgtSlot);

            // 已挂过（例如启动器重启、游戏没重启）：槽位里的“原函数指针”其实是上次的桩，
            // 不在任何模块范围内。直接复用它的数据区改倍率，不重复挂接。
            if (realQpc != IntPtr.Zero && !InAnyModule(mods, realQpc))
            {
                IntPtr oldBuf = (IntPtr)((long)realQpc & ~0xFFFL);
                _hProc = h;
                _pid = pid;
                _speedAddr = Add(oldBuf, OffSpeed);
                return true;
            }

            // 原指针必须落在系统模块内，才算导入表布局没变
            if (realQpc == IntPtr.Zero || !InAnyModule(mods, realQpc)) { CloseHandle(h); return false; }
            if (realG64 != IntPtr.Zero && !InAnyModule(mods, realG64)) realG64 = IntPtr.Zero;
            if (realG32 != IntPtr.Zero && !InAnyModule(mods, realG32)) realG32 = IntPtr.Zero;
            if (realTgt != IntPtr.Zero && !InAnyModule(mods, realTgt)) realTgt = IntPtr.Zero;

            IntPtr buf = VirtualAllocEx(h, IntPtr.Zero, new UIntPtr(0x1000), MemCommitReserve, PageExecuteReadWrite);
            if (buf == IntPtr.Zero) { CloseHandle(h); return false; }

            int offQpc = 0x80;
            byte[] stubQpc = BuildStub(0, offQpc, OffLastQpc, OffVirtQpc, OffRealQpc);
            int offG64 = Align16(offQpc + stubQpc.Length);
            byte[] stubG64 = BuildStub(1, offG64, OffLastG64, OffVirtG64, OffRealG64);
            int offG32 = Align16(offG64 + stubG64.Length);
            byte[] stubG32 = BuildStub(2, offG32, OffLastG32, OffVirtG32, OffRealG32);
            int offTgt = Align16(offG32 + stubG32.Length);
            byte[] stubTgt = BuildStub(2, offTgt, OffLastTgt, OffVirtTgt, OffRealTgt);

            // 数据区：锁、倍率、各计数器的基准值与原函数指针
            byte[] data = new byte[0x80];
            long qpcNow; QueryPerformanceCounter(out qpcNow);
            long g64Now = (long)GetTickCount64();
            long g32Now = GetTickCount();
            long tgtNow = timeGetTime();
            PutInt64(data, OffLock, 0);
            PutDouble(data, OffSpeed, 1.0);
            PutInt64(data, OffLastQpc, qpcNow); PutInt64(data, OffVirtQpc, qpcNow);
            PutInt64(data, OffLastG64, g64Now); PutInt64(data, OffVirtG64, g64Now);
            PutInt64(data, OffLastG32, g32Now); PutInt64(data, OffVirtG32, g32Now);
            PutInt64(data, OffLastTgt, tgtNow); PutInt64(data, OffVirtTgt, tgtNow);
            PutInt64(data, OffRealQpc, realQpc.ToInt64());
            PutInt64(data, OffRealG64, realG64.ToInt64());
            PutInt64(data, OffRealG32, realG32.ToInt64());
            PutInt64(data, OffRealTgt, realTgt.ToInt64());

            UIntPtr written;
            if (!WriteProcessMemory(h, buf, data, new UIntPtr((uint)data.Length), out written)) { CloseHandle(h); return false; }
            WriteProcessMemory(h, Add(buf, offQpc), stubQpc, new UIntPtr((uint)stubQpc.Length), out written);
            WriteProcessMemory(h, Add(buf, offG64), stubG64, new UIntPtr((uint)stubG64.Length), out written);
            WriteProcessMemory(h, Add(buf, offG32), stubG32, new UIntPtr((uint)stubG32.Length), out written);
            WriteProcessMemory(h, Add(buf, offTgt), stubTgt, new UIntPtr((uint)stubTgt.Length), out written);

            if (!PatchSlot(h, qpcSlot, Add(buf, offQpc))) { CloseHandle(h); return false; }
            if (sdlQpcSlot != IntPtr.Zero) PatchSlot(h, sdlQpcSlot, Add(buf, offQpc));
            if (realG64 != IntPtr.Zero) PatchSlot(h, g64Slot, Add(buf, offG64));
            if (realTgt != IntPtr.Zero) PatchSlot(h, tgtSlot, Add(buf, offTgt));
            if (realG32 != IntPtr.Zero) PatchSlot(h, g32Slot, Add(buf, offG32));

            _hProc = h;
            _pid = pid;
            _speedAddr = Add(buf, OffSpeed);
            return true;
        }

        static IntPtr Add(IntPtr a, int offset)
        {
            return new IntPtr(a.ToInt64() + offset);
        }

        static int Align16(int v) { return (v + 15) & ~15; }

        static void PutInt64(byte[] b, int off, long v)
        {
            byte[] t = BitConverter.GetBytes(v);
            Array.Copy(t, 0, b, off, 8);
        }

        static void PutDouble(byte[] b, int off, double v)
        {
            PutInt64(b, off, BitConverter.DoubleToInt64Bits(v));
        }

        static IntPtr ReadPtr(IntPtr h, IntPtr addr)
        {
            byte[] b = new byte[8];
            UIntPtr read;
            if (!ReadProcessMemory(h, addr, b, new UIntPtr(8), out read)) return IntPtr.Zero;
            return new IntPtr(BitConverter.ToInt64(b, 0));
        }

        static bool PatchSlot(IntPtr h, IntPtr slot, IntPtr value)
        {
            IntPtr page = (IntPtr)(slot.ToInt64() & ~0xFFFL);
            uint old;
            if (!VirtualProtectEx(h, page, new UIntPtr(0x1000), ProtoReadWrite, out old)) return false;
            UIntPtr written;
            bool ok = WriteProcessMemory(h, slot, BitConverter.GetBytes(value.ToInt64()), new UIntPtr(8), out written);
            uint ignore;
            VirtualProtectEx(h, page, new UIntPtr(0x1000), old != 0 ? old : ProtoReadOnly, out ignore);
            return ok;
        }

        static List<LoadedModule> EnumModules(IntPtr h)
        {
            var result = new List<LoadedModule>();
            var handles = new IntPtr[1024];
            uint needed;
            if (!EnumProcessModulesEx(h, handles, (uint)(handles.Length * IntPtr.Size), out needed, 0x03))
                return result;
            int count = (int)(needed / (uint)IntPtr.Size);
            if (count > handles.Length) count = handles.Length;
            var sb = new StringBuilder(300);
            for (int i = 0; i < count; i++)
            {
                sb.Length = 0;
                if (GetModuleFileNameEx(h, handles[i], sb, 300) == 0) continue;
                ModuleInfo mi;
                if (!GetModuleInformation(h, handles[i], out mi, (uint)Marshal.SizeOf(typeof(ModuleInfo)))) continue;
                var lm = new LoadedModule();
                lm.Base = mi.Base;
                lm.Size = mi.Size;
                lm.Name = Path.GetFileName(sb.ToString());
                result.Add(lm);
            }
            return result;
        }

        static LoadedModule FindModule(List<LoadedModule> mods, string name)
        {
            foreach (var m in mods)
            {
                if (string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)) return m;
            }
            return null;
        }

        static bool InAnyModule(List<LoadedModule> mods, IntPtr p)
        {
            long v = p.ToInt64();
            foreach (var m in mods)
            {
                long b = m.Base.ToInt64();
                if (v >= b && v < b + m.Size) return true;
            }
            return false;
        }

        // ---------------- 机器码生成（已验证） ----------------

        static void MovRipToReg(List<byte> c, int baseOff, byte rex, byte op, byte reg, int dataOff)
        {
            int d = dataOff - (baseOff + c.Count + 3 + 4);
            c.AddRange(new byte[] { rex, op, (byte)(0x05 | (reg << 3)),
                (byte)(d & 0xFF), (byte)((d >> 8) & 0xFF), (byte)((d >> 16) & 0xFF), (byte)((d >> 24) & 0xFF) });
        }

        static void MovRegToRip(List<byte> c, int baseOff, int dataOff, byte reg)
        {
            int d = dataOff - (baseOff + c.Count + 3 + 4);
            c.AddRange(new byte[] { 0x48, 0x89, (byte)(0x05 | (reg << 3)),
                (byte)(d & 0xFF), (byte)((d >> 8) & 0xFF), (byte)((d >> 16) & 0xFF), (byte)((d >> 24) & 0xFF) });
        }

        static void AddRipToReg(List<byte> c, int baseOff, int dataOff)
        {
            int d = dataOff - (baseOff + c.Count + 3 + 4);
            c.AddRange(new byte[] { 0x48, 0x03, 0x15,
                (byte)(d & 0xFF), (byte)((d >> 8) & 0xFF), (byte)((d >> 16) & 0xFF), (byte)((d >> 24) & 0xFF) });
        }

        static void MulSdRip(List<byte> c, int baseOff, int dataOff)
        {
            int d = dataOff - (baseOff + c.Count + 4 + 4);
            c.AddRange(new byte[] { 0xF2, 0x0F, 0x59, 0x05,
                (byte)(d & 0xFF), (byte)((d >> 8) & 0xFF), (byte)((d >> 16) & 0xFF), (byte)((d >> 24) & 0xFF) });
        }

        static void LockCmpxchgRip(List<byte> c, int baseOff, int dataOff)
        {
            int d = dataOff - (baseOff + c.Count + 4 + 4);
            c.AddRange(new byte[] { 0xF0, 0x0F, 0xB1, 0x15,
                (byte)(d & 0xFF), (byte)((d >> 8) & 0xFF), (byte)((d >> 16) & 0xFF), (byte)((d >> 24) & 0xFF) });
        }

        static void MovImmToLockRip(List<byte> c, int baseOff, int dataOff)
        {
            // C7 05 disp32 imm32 = 10 字节，RIP 基址 = 指令起点 + 10
            int d = dataOff - (baseOff + c.Count + 10);
            c.AddRange(new byte[] { 0xC7, 0x05,
                (byte)(d & 0xFF), (byte)((d >> 8) & 0xFF), (byte)((d >> 16) & 0xFF), (byte)((d >> 24) & 0xFF), 0, 0, 0, 0 });
        }

        // kind: 0 = BOOL f(LARGE_INTEGER*)；1 = ulong f()；2 = uint f()
        static byte[] BuildStub(int kind, int baseOff, int lastOff, int virtOff, int realOff)
        {
            var c = new List<byte>();
            c.AddRange(new byte[] { 0x48, 0x83, 0xEC, 0x38 });                   // sub rsp,0x38
            if (kind == 0) c.AddRange(new byte[] { 0x48, 0x89, 0x4C, 0x24, 0x30 }); // 暂存输出参数指针
            int lockStart = c.Count;
            c.AddRange(new byte[] { 0xBA, 0x01, 0x00, 0x00, 0x00 });              // mov edx,1
            c.AddRange(new byte[] { 0x31, 0xC0 });                                 // xor eax,eax
            LockCmpxchgRip(c, baseOff, OffLock);                                   // 自旋取锁
            int jnzPos = c.Count; c.AddRange(new byte[] { 0x75, 0x00 });
            if (kind == 0) c.AddRange(new byte[] { 0x48, 0x8D, 0x4C, 0x24, 0x20 }); // lea rcx,[rsp+0x20]
            MovRipToReg(c, baseOff, 0x48, 0x8B, 0, realOff);                       // call 原函数
            c.AddRange(new byte[] { 0xFF, 0xD0 });
            int jzPos = -1;
            if (kind == 0)
            {
                c.AddRange(new byte[] { 0x85, 0xC0 });
                jzPos = c.Count; c.AddRange(new byte[] { 0x74, 0x00 });
                c.AddRange(new byte[] { 0x48, 0x8B, 0x44, 0x24, 0x20 });           // 取真实计数
            }
            else if (kind == 2)
            {
                c.AddRange(new byte[] { 0x89, 0xC0 });                             // 32 位返回值零扩展
            }
            MovRipToReg(c, baseOff, 0x48, 0x8B, 1, lastOff);                       // rcx = last
            c.AddRange(new byte[] { 0x48, 0x89, 0xC2 });                           // rdx = 真实值
            c.AddRange(new byte[] { 0x48, 0x29, 0xCA });                           // delta
            if (kind == 2) c.AddRange(new byte[] { 0x48, 0x63, 0xD2 });            // 32 位回绕安全
            c.AddRange(new byte[] { 0xF2, 0x48, 0x0F, 0x2A, 0xC2 });               // cvtsi2sd
            MulSdRip(c, baseOff, OffSpeed);                                        // × 倍率
            c.AddRange(new byte[] { 0xF2, 0x48, 0x0F, 0x2D, 0xD0 });               // 取整
            AddRipToReg(c, baseOff, virtOff);                                      // virt += 缩放后间隔
            MovRegToRip(c, baseOff, virtOff, 2);
            MovRegToRip(c, baseOff, lastOff, 0);                                   // last = 真实值
            if (kind == 0)
            {
                c.AddRange(new byte[] { 0x48, 0x8B, 0x4C, 0x24, 0x30, 0x48, 0x89, 0x11 }); // 写回输出参数
                c.AddRange(new byte[] { 0xB8, 0x01, 0x00, 0x00, 0x00 });           // 返回 TRUE
            }
            else if (kind == 1) c.AddRange(new byte[] { 0x48, 0x89, 0xD0 });       // 返回 64 位
            else c.AddRange(new byte[] { 0x89, 0xD0 });                            // 返回 32 位
            int jmpPos = c.Count; c.AddRange(new byte[] { 0xEB, 0x00 });
            int failPos = -1;
            if (kind == 0) { failPos = c.Count; c.AddRange(new byte[] { 0x31, 0xC0 }); }
            int unlockPos = c.Count;
            MovImmToLockRip(c, baseOff, OffLock);                                  // 释放锁
            c.AddRange(new byte[] { 0x48, 0x83, 0xC4, 0x38, 0xC3 });               // add rsp,0x38; ret
            byte[] arr = c.ToArray();
            arr[jnzPos + 1] = (byte)(sbyte)(lockStart - (jnzPos + 2));
            arr[jmpPos + 1] = (byte)(sbyte)(unlockPos - (jmpPos + 2));
            if (jzPos >= 0) arr[jzPos + 1] = (byte)(sbyte)(failPos - (jzPos + 2));
            return arr;
        }
    }

    // ===================== 引擎预算阈值提升（进程内写内存，不改磁盘文件） =====================
    // 弹射物 22 / 音效 56 是引擎开发期 sanity 断言，Magia ilimitada+高等级祝福必超。
    // 这里把阈值直接提到 120 / 512：只写当前游戏进程内存，游戏退出自动失效。
    // 120 是弹射物安全上限：cmp 的 imm8 有符号（<=127），且通用对象池 217 - 敌方遭遇预算 65 需留余量。
    // 写前校验指令签名/旧值，游戏版本变化不匹配时自动跳过并记 patch_debug.log。
    static class BudgetPatch
    {
        const int RvaProjCmp = 0xFAA40;     // 48 83 F8 16 : cmp rax,22（ProjectileManager::Update），imm8 在 +3
        const int RvaProjMsgImm = 0xFAAC8;  // 断言消息里那个 22 的 imm32
        const byte ProjNew = 64;             // 22→64，低于分类型池最小 81，安全裕度充足
        // 音效预算 56 是引擎每帧重算的全局变量（实测写 512 后立刻回落 56），写内存无效，改由 Lua 源头节流
        // Bink 转场视频"解码跟不上"dev 断言（Bink.cpp:1744）：加速播放时钟超解码产能即触发。
        // 守卫 cmp 是无符号比较、落后差值为负时抬阈值无效；故直接在断言调用点把 call 换 mov al,1+nop，
        // 使后续 test al,al 恒走"忽略"分支，与触发路径无关（call 后必须紧跟 84 C0 test al,al 才允许改）。
        static readonly int[] RvaBinkCall = { 0x2675B3, 0x267640 };

        static int _pid;
        static IntPtr _h = IntPtr.Zero;
        static bool _projDone;
        static bool _binkDone;
        static int _logSeq;

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr read);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, UIntPtr size, out UIntPtr written);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, UIntPtr size, uint newProtect, out uint oldProtect);
        [DllImport("psapi.dll", SetLastError = true)] static extern bool EnumProcessModulesEx(IntPtr h, [Out] IntPtr[] mods, uint cb, out uint needed, uint filter);
        [DllImport("psapi.dll", SetLastError = true)] static extern bool GetModuleInformation(IntPtr h, IntPtr mod, out ModuleInfo info, uint cb);

        [StructLayout(LayoutKind.Sequential)]
        struct ModuleInfo
        {
            public IntPtr Base;
            public uint Size;
            public IntPtr Entry;
        }

        public static void Ensure()
        {
            try
            {
                var procs = Process.GetProcessesByName("Hades2");
                if (procs.Length == 0) { Reset(); return; }
                int pid = procs[0].Id;
                if (pid != _pid || _h == IntPtr.Zero)
                {
                    Reset();
                    _pid = pid;
                    _h = OpenProcess(0x0008 | 0x0010 | 0x0020 | 0x0400, false, pid);
                    _logSeq = 0;
                }
                if (_h == IntPtr.Zero) return;
                IntPtr b = ExeBase(_h);
                if (b == IntPtr.Zero) return;
                if (!_projDone) _projDone = PatchProj(b);
                if (!_binkDone) _binkDone = PatchBink(b);
            }
            catch { }
        }

        static void Reset()
        {
            if (_h != IntPtr.Zero) { try { CloseHandle(_h); } catch { } }
            _h = IntPtr.Zero;
            _pid = 0;
            _projDone = false;
            _binkDone = false;
            _logSeq = 0;
        }

        static IntPtr ExeBase(IntPtr h)
        {
            var mods = new IntPtr[64];
            uint needed;
            if (!EnumProcessModulesEx(h, mods, (uint)(mods.Length * IntPtr.Size), out needed, 0x03)) return IntPtr.Zero;
            ModuleInfo mi;
            if (!GetModuleInformation(h, mods[0], out mi, (uint)Marshal.SizeOf(typeof(ModuleInfo)))) return IntPtr.Zero;
            return mi.Base;
        }

        static bool PatchProj(IntPtr b)
        {
            IntPtr at = Add(b, RvaProjCmp);
            byte[] sig = Read(at, 4);
            if (sig == null) return false;
            // 指令必须是 cmp r64/r32, imm8（83 F8 xx）；第 4 字节才是 imm8，第 1 字节是 REX 前缀
            if (sig[1] != 0x83 || sig[2] != 0xF8)
            {
                Log("proj sig mismatch base+" + RvaProjCmp.ToString("X") + " =[" + Hex(sig) + "] skip");
                return true;
            }
            // 修复历史误写：曾把新阈值写到 REX 前缀字节（0x48→0x78/0x40），先还原 REX=0x48
            if (sig[0] != 0x48)
            {
                if (!WriteProt(at, new byte[] { 0x48 })) return false;
                Log("proj REX prefix repaired to 0x48 (was 0x" + sig[0].ToString("X2") + ")");
            }
            IntPtr immAt = Add(at, 3); // imm8 真正位置 = cmp+3
            byte[] imm = Read(immAt, 1);
            if (imm == null) return false;
            if (imm[0] != ProjNew)
            {
                if (imm[0] != 0x16 && imm[0] != ProjNew) { Log("proj imm unexpected 0x" + imm[0].ToString("X2") + " skip"); return true; }
                if (!WriteProt(immAt, new byte[] { ProjNew })) return false;
            }
            // 消息 imm32 同步（仅当还是 22 时写）
            byte[] msg = Read(Add(b, RvaProjMsgImm), 4);
            if (msg != null && BitConverter.ToInt32(msg, 0) == 22)
                WriteProt(Add(b, RvaProjMsgImm), BitConverter.GetBytes((int)ProjNew));
            byte[] back = Read(immAt, 1);
            if (back == null || back[0] != ProjNew) { Log("proj write-back verify FAIL"); return false; }
            Log("proj budget 22 -> " + ProjNew + " (imm8 at +3)");
            return true;
        }

        static bool PatchBink(IntPtr b)
        {
            bool all = true;
            foreach (int rva in RvaBinkCall)
            {
                IntPtr at = Add(b, rva);
                byte[] sig = Read(at, 7);
                if (sig == null) { all = false; continue; }
                if (sig[0] == 0xB0 && sig[1] == 0x01) continue; // 已补，幂等跳过
                // call <assert helper> (E8 rel32) 后必须紧跟 84 C0 (test al,al)
                if (sig[0] != 0xE8 || sig[5] != 0x84 || sig[6] != 0xC0)
                {
                    Log("bink call sig mismatch base+" + rva.ToString("X") + " =[" + Hex(sig) + "] skip");
                    continue;
                }
                // mov al,1 ; nop ; nop ; nop  → test al,al 非零 → jnz 跳过 int3
                if (!WriteProt(at, new byte[] { 0xB0, 0x01, 0x90, 0x90, 0x90 })) { all = false; continue; }
                byte[] back = Read(at, 2);
                if (back == null || back[0] != 0xB0 || back[1] != 0x01) { all = false; continue; }
                Log("bink assert call neutralized (mov al,1) at +" + rva.ToString("X"));
            }
            return all;
        }

        static byte[] Read(IntPtr at, int n)
        {
            byte[] b = new byte[n];
            UIntPtr got;
            if (!ReadProcessMemory(_h, at, b, new UIntPtr((uint)n), out got) || got.ToUInt64() != (ulong)n) return null;
            return b;
        }

        static bool WriteProt(IntPtr at, byte[] data)
        {
            IntPtr page = new IntPtr(at.ToInt64() & ~0xFFFL);
            uint old;
            if (!VirtualProtectEx(_h, page, new UIntPtr(0x1000), 0x04, out old)) return false;
            UIntPtr written;
            bool ok = WriteProcessMemory(_h, at, data, new UIntPtr((uint)data.Length), out written);
            uint ignore;
            VirtualProtectEx(_h, page, new UIntPtr(0x1000), old, out ignore);
            return ok && written.ToUInt64() == (ulong)data.Length;
        }

        static IntPtr Add(IntPtr a, int off)
        {
            return new IntPtr(a.ToInt64() + off);
        }

        static string Hex(byte[] data)
        {
            return BitConverter.ToString(data).Replace("-", " ");
        }

        static void Log(string s)
        {
            try
            {
                _logSeq++;
                File.AppendAllText(Path.Combine(Program.ExeDir, "patch_debug.log"),
                    DateTime.Now.ToString("HH:mm:ss") + " #" + _logSeq + " " + s + Environment.NewLine);
            }
            catch { }
        }
    }

    // ===================== 视觉系统（星夜靛蓝 + 圣殿月金 + 炽焰琥珀 + 巫术翠光） =====================

    static class C
    {
        // 主底色：明朗深邃的星夜靛蓝（告别死黑沉闷，保留清晰层次与高级通透感）
        public static readonly Color BgTop = Color.FromArgb(24, 29, 44);
        public static readonly Color BgBottom = Color.FromArgb(14, 18, 30);
        public static readonly Color SidebarBg = Color.FromArgb(26, 31, 48);
        public static readonly Color SidebarLine = Color.FromArgb(62, 72, 102);

        // 卡片/面板色：半透明星夜蓝玻璃（透出月轮法阵亮色氛围，同时字迹极度锐利）
        public static readonly Color PlateTop = Color.FromArgb(36, 43, 64);
        public static readonly Color PlateBottom = Color.FromArgb(25, 31, 48);
        public static readonly Color PlateBorder = Color.FromArgb(84, 96, 132);
        public static readonly Color PlateTopA = Color.FromArgb(218, 36, 43, 64);
        public static readonly Color PlateBottomA = Color.FromArgb(230, 24, 30, 46);
        public static readonly Color PlateBorderA = Color.FromArgb(225, 104, 118, 158);

        // 三原色体系：
        //   1. 圣殿月金（面板标题、框架高光、重要引导）
        //   2. 炽焰琥珀橙（墨利诺厄战裙色 —— 唯一主行动按钮）
        //   3. 巫术翠光（开启状态、运行中连接灯、次主按钮）
        public static readonly Color Gold = Color.FromArgb(242, 200, 120);         // 圣殿月金
        public static readonly Color GoldBright = Color.FromArgb(255, 232, 178);   // 亮月金
        public static readonly Color GoldDim = Color.FromArgb(164, 134, 82);       // 暖暗金边
        public static readonly Color Flame = Color.FromArgb(244, 128, 52);         // 墨利诺厄炽焰橙
        public static readonly Color FlameBright = Color.FromArgb(255, 168, 86);   // 亮橙
        public static readonly Color FlameDark = Color.FromArgb(190, 82, 26);      // 深橙
        public static readonly Color Accent = Color.FromArgb(86, 236, 184);        // 巫术翠光
        public static readonly Color AccentBright = Color.FromArgb(184, 255, 228); // 亮翠绿
        public static readonly Color AccentDeep = Color.FromArgb(28, 72, 62);      // 深翠底

        // 文本层级（清亮象牙白 + 银蓝次字，绝不发灰发死）
        public static readonly Color Parchment = Color.FromArgb(248, 246, 240);    // 象牙主字
        public static readonly Color Muted = Color.FromArgb(190, 198, 218);        // 银蓝次字
        public static readonly Color Faint = Color.FromArgb(148, 158, 184);        // 柔灰蓝弱字
        public static readonly Color Green = Color.FromArgb(86, 236, 184);

        // 输入框与日志（略深于卡片形成精致凹槽，但不死黑）
        public static readonly Color FieldBg = Color.FromArgb(18, 22, 34);
        public static readonly Color FieldOffBg = Color.FromArgb(22, 27, 41);
        public static readonly Color FieldFocusBg = Color.FromArgb(24, 34, 52);
        public static readonly Color FieldBorder = Color.FromArgb(82, 96, 134);
        public static readonly Color LogBg = Color.FromArgb(18, 22, 34);

        // 徽章
        public static readonly Color ChipBgA = Color.FromArgb(225, 32, 39, 58);
        public static readonly Color ChipBorderA = Color.FromArgb(210, 118, 130, 168);
    }

    static class Ui
    {
        // 字体体系：
        //   Serif（标题/面板标题/品牌）：优先 Noto Serif SC SemiBold → Noto Serif SC → 华文中宋 → 宋体
        //   Sans（正文/按钮/列表）：优先 Noto Sans SC → 微软雅黑 UI
        //   SansMed（强调按钮/副标题/角标）：优先 Noto Sans SC Medium → Noto Sans SC Bold → 微软雅黑 UI Bold
        public static readonly string SerifName = PickFirst("Noto Serif SC SemiBold", "Noto Serif SC", "Source Han Serif SC", "华文中宋", "STZhongsong", "STSong", "SimSun");
        public static readonly string SerifHeavyName = PickFirst("Noto Serif SC Black", "Noto Serif SC SemiBold", "Noto Serif SC", "华文中宋", "Georgia");
        public static readonly string SansName = PickFirst("Noto Sans SC", "Source Han Sans SC", "Microsoft YaHei UI");
        public static readonly string SansMedName = PickFirst("Noto Sans SC Medium", "Noto Sans SC", "Microsoft YaHei UI");

        private static string PickFirst(params string[] cand)
        {
            foreach (var n in cand)
            {
                try { using (var ff = new FontFamily(n)) { return n; } }
                catch { }
            }
            return "Microsoft YaHei UI";
        }
        public static Font Serif(float size, bool bold)
        {
            try
            {
                string name = bold ? SerifName : PickFirst("Noto Serif SC", "华文中宋", "Microsoft YaHei UI");
                var ff = new FontFamily(name);
                // Noto Serif SC SemiBold 自带恰到好处的半粗字重，无需再用 GDI 伪粗体拉糊
                bool needBold = bold && !name.Contains("SemiBold") && !name.Contains("Black");
                var style = (needBold && ff.IsStyleAvailable(FontStyle.Bold)) ? FontStyle.Bold : FontStyle.Regular;
                return new Font(ff, size, style);
            }
            catch
            {
                return new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            }
        }
        public static Font BrandSerif(float size)
        {
            try
            {
                var ff = new FontFamily(SerifHeavyName);
                bool needBold = !SerifHeavyName.Contains("Black") && !SerifHeavyName.Contains("SemiBold");
                return new Font(ff, size, (needBold && ff.IsStyleAvailable(FontStyle.Bold)) ? FontStyle.Bold : FontStyle.Regular);
            }
            catch { return Serif(size, true); }
        }
        public static Font Sans(float size, bool bold = false)
        {
            try
            {
                string name = bold ? SansMedName : SansName;
                var ff = new FontFamily(name);
                bool needBold = bold && !name.Contains("Medium");
                var style = (needBold && ff.IsStyleAvailable(FontStyle.Bold)) ? FontStyle.Bold : FontStyle.Regular;
                return new Font(ff, size, style);
            }
            catch
            {
                return new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        // 切角矩形（哈迪斯式棱面，而不是圆角）
        public static GraphicsPath Chamfer(Rectangle r, int cut)
        {
            var p = new GraphicsPath();
            int c = Math.Max(0, cut);
            p.AddPolygon(new Point[] {
                new Point(r.X + c, r.Y),
                new Point(r.Right - c, r.Y),
                new Point(r.Right, r.Y + c),
                new Point(r.Right, r.Bottom - c),
                new Point(r.Right - c, r.Bottom),
                new Point(r.X + c, r.Bottom),
                new Point(r.X, r.Bottom - c),
                new Point(r.X, r.Y + c),
            });
            p.CloseFigure();
            return p;
        }

        // 胶囊形（拨动开关轨道）
        public static GraphicsPath Pill(Rectangle r)
        {
            int d = Math.Min(r.Height, r.Width);
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 90, 180);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            p.CloseFigure();
            return p;
        }

        // 圆角矩形
        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            if (radius <= 0) { p.AddRectangle(r); return p; }
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Glow(Graphics g, PointF c, float radius, Color color)
        {
            var path = new GraphicsPath();
            path.AddEllipse(c.X - radius, c.Y - radius, radius * 2, radius * 2);
            using (var pgb = new PathGradientBrush(path))
            {
                pgb.CenterColor = color;
                pgb.SurroundColors = new Color[] { Color.FromArgb(0, color) };
                pgb.CenterPoint = c;
                g.FillPath(pgb, path);
            }
        }

        // 面板底：柔和深影 + 暗石墨渐变 + 细冷边 + 顶部细微内高光 + 冥界月金四角折线
        public static void DrawPlate(Graphics g, Rectangle bounds, Color top, Color bottom, Color border, int cut, bool cornerTicks)
        {
            var shadow = new Rectangle(bounds.X + 2, bounds.Y + 4, bounds.Width - 2, bounds.Height - 2);
            using (var sp = Chamfer(shadow, cut))
            using (var sb = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
                g.FillPath(sb, sp);

            using (var path = Chamfer(bounds, cut))
            using (var fill = new LinearGradientBrush(bounds, top, bottom, LinearGradientMode.Vertical))
            {
                g.FillPath(fill, path);
                using (var pen = new Pen(border, 1f))
                    g.DrawPath(pen, path);
                // 顶部细微月光高光
                using (var pen = new Pen(Color.FromArgb(42, 232, 214, 174), 1f))
                    g.DrawLine(pen, bounds.X + cut + 4, bounds.Y + 1, bounds.Right - cut - 4, bounds.Y + 1);
            }
            if (cornerTicks)
            {
                // 四角冥界月金折线
                using (var pen = new Pen(Color.FromArgb(165, C.Gold), 1.35f))
                {
                    int inset = cut + 2, len = 10;
                    g.DrawLine(pen, bounds.X + inset, bounds.Y + 1, bounds.X + inset + len, bounds.Y + 1);
                    g.DrawLine(pen, bounds.X + 1, bounds.Y + inset, bounds.X + 1, bounds.Y + inset + len);
                    g.DrawLine(pen, bounds.Right - inset - len, bounds.Y + 1, bounds.Right - inset, bounds.Y + 1);
                    g.DrawLine(pen, bounds.Right - 1, bounds.Y + inset, bounds.Right - 1, bounds.Y + inset + len);
                    g.DrawLine(pen, bounds.X + inset, bounds.Bottom - 1, bounds.X + inset + len, bounds.Bottom - 1);
                    g.DrawLine(pen, bounds.X + 1, bounds.Bottom - inset - len, bounds.X + 1, bounds.Bottom - inset);
                    g.DrawLine(pen, bounds.Right - inset - len, bounds.Bottom - 1, bounds.Right - inset, bounds.Bottom - 1);
                    g.DrawLine(pen, bounds.Right - 1, bounds.Bottom - inset - len, bounds.Right - 1, bounds.Bottom - inset);
                }
            }
        }
    }

    // 拨动开关：旧金轨道、暖色光晕
    public class ToggleSwitch : Control
    {
        private bool _checked;
        private bool _hover;
        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public event EventHandler CheckedChanged;
        public event EventHandler UserToggled;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(38, 20);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Checked = !_checked;
            if (UserToggled != null) UserToggled(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var sp = Parent as SectionPanel;
            if (sp != null) sp.PaintSurface(g, this);
            else g.Clear(BackColor);
            int w = Width - 1, h = Height - 1;

            Rectangle track = new Rectangle(0, 0, w, h);
            using (var path = Ui.Pill(track))
            {
                if (_checked)
                {
                    // 清爽明亮的巫术翠光轨道
                    using (var b = new LinearGradientBrush(track, Color.FromArgb(68, 214, 174), Color.FromArgb(30, 146, 120), LinearGradientMode.Vertical))
                        g.FillPath(b, path);
                    using (var pen = new Pen(Color.FromArgb(180, 176, 255, 232), 1f))
                        g.DrawPath(pen, path);
                }
                else
                {
                    Color top = _hover ? Color.FromArgb(62, 74, 106) : Color.FromArgb(46, 56, 82);
                    Color bottom = _hover ? Color.FromArgb(46, 56, 84) : Color.FromArgb(34, 42, 64);
                    using (var b = new LinearGradientBrush(track, top, bottom, LinearGradientMode.Vertical))
                        g.FillPath(b, path);
                    using (var pen = new Pen(_hover ? Color.FromArgb(145, C.Gold) : Color.FromArgb(88, 102, 140), 1f))
                        g.DrawPath(pen, path);
                }
            }

            int d = h - 4;
            int kx = _checked ? (w - d - 2) : 2;
            using (var b = new SolidBrush(Color.FromArgb(65, 0, 0, 0)))
                g.FillEllipse(b, kx + 1, 3, d, d);
            using (var b = new SolidBrush(_checked ? Color.FromArgb(248, 255, 252) : Color.FromArgb(174, 186, 212)))
                g.FillEllipse(b, kx, 2, d, d);
            using (var b = new SolidBrush(Color.FromArgb(_checked ? 110 : 36, 255, 255, 255)))
                g.FillEllipse(b, kx + d / 4, 2 + d / 5, d / 3, d / 4);
        }
    }

    // 分组面板：半透明切角石板 + 标题 + 计数；行文字由面板自绘（不使用 Label 控件）
    public class SectionPanel : Panel
    {
        public string Title = "";
        public string Count = "";
        public string GroupKey = "";   // 所属板块键（Detalhes dos recursos页按它切换分类面板的可见性）
        public readonly List<RowInfo> Rows = new List<RowInfo>();
        public readonly List<string> Notes = new List<string>();   // 说明型面板的纯文字行（Recursos e reescolhas页的「本页说明”）
        public string FooterWarning = "";                            // 面板底部警示行（琥珀红）
        public string HeaderHint = "";                               // 标题栏右侧动态提示（替代 Count）
        public bool HeaderHintWarn = false;                          // HeaderHint 是否用警示色
        public bool DimBanRows = false;                              // 祈愿生效时淡化 ban* 行文字
        public int RowHeight = 32;                                  // 本面板行距（默认 32；资源页放宽到 40）
        private static readonly Font RowFont = Ui.Sans(9.5F);
        private static readonly Font TitleFont = Ui.Serif(11F, true);
        private static readonly Font CountFont = Ui.Sans(9F);
        private static readonly Font NoteFont = Ui.Sans(9.5F);
        private Bitmap _surface;

        public SectionPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = C.PlateTop;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            if (_surface != null) { _surface.Dispose(); _surface = null; }
        }

        protected override void Dispose(bool disposing)
        {
            if (_surface != null) { _surface.Dispose(); _surface = null; }
            base.Dispose(disposing);
        }

        // 面板自身表面（主视觉 + 半透明石板）缓存，供子控件精确取用
        private void EnsureSurface()
        {
            if (_surface != null && _surface.Width == Width && _surface.Height == Height) return;
            if (_surface != null) { _surface.Dispose(); _surface = null; }
            if (Width <= 0 || Height <= 0) return;
            _surface = new Bitmap(Width, Height);
            using (var g = Graphics.FromImage(_surface))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var form = FindForm() as MainForm;
                if (form != null)
                    form.PaintBackdropRegion(g, form.FormOffset(this));
                else
                    g.Clear(C.BgTop);
                Ui.DrawPlate(g, new Rectangle(0, 0, Width - 1, Height - 1),
                    C.PlateTopA, C.PlateBottomA, C.PlateBorderA, 12, true);
                // 超过 3 行时将柔和斑马底纹直接烘入面板缓存，确保子控件 PaintSurface 零接缝
                if (Rows.Count > 1)
                {
                    int maxRowIdx = 0;
                    for (int i = 0; i < Rows.Count; i++)
                    {
                        int rIdx = i / 2;
                        if (rIdx > maxRowIdx) maxRowIdx = rIdx;
                    }
                    if (maxRowIdx >= 3)
                    {
                        using (var zb = new SolidBrush(Color.FromArgb(14, 150, 175, 235)))
                        {
                            for (int r = 1; r <= maxRowIdx; r += 2)
                            {
                                int ry = Rows[r * 2].LabelRect.Top - 4;
                                g.FillRectangle(zb, 14, ry, Width - 28, RowHeight - 2);
                            }
                        }
                    }
                }
            }
        }

        // 给小控件（开关/输入框）合成它下方的背景：直接从面板表面精确裁剪，保证零色差、零方形边界
        public void PaintSurface(Graphics g, Control child)
        {
            EnsureSurface();
            if (_surface == null) { g.Clear(C.BgTop); return; }
            var src = new Rectangle(child.Left, child.Top, child.Width, child.Height);
            if (src.Right > _surface.Width) src.Width = Math.Max(0, _surface.Width - src.X);
            if (src.Bottom > _surface.Height) src.Height = Math.Max(0, _surface.Height - src.Y);
            g.DrawImage(_surface, new Rectangle(0, 0, src.Width, src.Height), src, GraphicsUnit.Pixel);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            EnsureSurface();
            if (_surface != null)
                g.DrawImageUnscaled(_surface, 0, 0);
            else
                g.Clear(C.BgTop);

            // 标题前的圣殿月金菱形徽记 + 细腻防锯齿衬线标题
            using (var b = new SolidBrush(C.Gold))
                g.FillPolygon(b, new[] { new Point(21, 14), new Point(26, 19), new Point(21, 24), new Point(16, 19) });
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var b = new SolidBrush(C.GoldBright))
                g.DrawString(Title, TitleFont, b, 32, 9);

            if (!string.IsNullOrEmpty(HeaderHint))
            {
                using (var b = new SolidBrush(HeaderHintWarn ? Color.FromArgb(255, 226, 138, 76) : C.GoldBright))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Far };
                    g.DrawString(HeaderHint, CountFont, b, new RectangleF(0, 12, Width - 20, 20), sf);
                }
            }
            else if (!string.IsNullOrEmpty(Count))
            {
                using (var b = new SolidBrush(C.Muted))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Far };
                    g.DrawString(Count, CountFont, b, new RectangleF(0, 12, Width - 20, 20), sf);
                }
            }
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int ruleY = 34;
            var ruleRect = new Rectangle(18, ruleY, Width - 36, 1);
            using (var brush = new LinearGradientBrush(ruleRect, Color.FromArgb(175, C.Gold), Color.FromArgb(18, C.Gold), LinearGradientMode.Horizontal))
                g.FillRectangle(brush, ruleRect);

            // 两列布局时画极淡中缝分割线，提升双列扫描清晰度（底部留出心愿摘要等横跨区）
            if (Rows.Count > 1)
            {
                int midX = Width / 2;
                int topY = 44;
                int maxRowBot = 0;
                for (int i = 0; i < Rows.Count; i++)
                {
                    if (Rows[i].LabelRect.Bottom > maxRowBot) maxRowBot = Rows[i].LabelRect.Bottom;
                }
                int botY = Math.Min(Height - 14, maxRowBot + 4);
                if (botY > topY + 20)
                {
                    using (var pen = new Pen(Color.FromArgb(48, C.Gold), 1f))
                        g.DrawLine(pen, midX, topY, midX, botY);
                }
            }

            foreach (var row in Rows)
            {
                bool on = row.Item.LiveResource || (row.Item.Check != null && row.Item.Check.Checked);
                if (row.Item.LiveResource)
                {
                    bool dirty = row.Item.Check != null && row.Item.Check.Checked;
                    using (var dot = new SolidBrush(dirty ? C.Accent : Color.FromArgb(145, C.GoldDim)))
                    {
                        int dx = row.LabelRect.X - 11, dy = row.LabelRect.Y + row.LabelRect.Height / 2;
                        g.FillPolygon(dot, new[] { new Point(dx, dy - 3), new Point(dx + 3, dy), new Point(dx, dy + 3), new Point(dx - 3, dy) });
                    }
                }
                Color textCol = on ? C.Parchment : Color.FromArgb(188, 196, 218);
                if (DimBanRows && row.Item.Key != null && row.Item.Key.StartsWith("ban", StringComparison.Ordinal))
                    textCol = Color.FromArgb(115, 124, 142);
                TextRenderer.DrawText(g, row.Item.Label, RowFont, row.LabelRect, textCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }

            if (!string.IsNullOrEmpty(FooterWarning))
            {
                int maxBot = 40;
                foreach (var r in Rows) if (r.LabelRect.Bottom > maxBot) maxBot = r.LabelRect.Bottom;
                int wy = Math.Max(maxBot + 10, Height - 40);
                using (var wb = new SolidBrush(Color.FromArgb(255, 226, 138, 76)))
                {
                    TextRenderer.DrawText(g, "⚠", Ui.Sans(9.5F, true), new Rectangle(20, wy, 24, 24), Color.FromArgb(255, 226, 138, 76),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, FooterWarning, RowFont, new Rectangle(42, wy, Width - 62, 24), Color.FromArgb(255, 226, 138, 76),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
            }

            if (Notes.Count > 0)
            {
                using (var dot = new SolidBrush(Color.FromArgb(175, C.Gold)))
                {
                    for (int i = 0; i < Notes.Count; i++)
                    {
                        int ny = 48 + i * 28;
                        g.FillPolygon(dot, new[] { new Point(21, ny + 7), new Point(25, ny + 11), new Point(21, ny + 15), new Point(17, ny + 11) });
                        TextRenderer.DrawText(g, Notes[i], NoteFont, new Rectangle(34, ny, Width - 54, 22), C.Muted,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                    }
                }
            }
        }
    }

    public class RowInfo
    {
        public ModItem Item;
        public Rectangle LabelRect;
    }

    // 数值输入框：内嵌式石板字段
    public class ValueField : Panel, IValueField
    {
        public readonly TextBox Inner;
        public string Unit = "";   // 右侧单位后缀（倍率类显示 ×），空 = 不显示
        private static readonly Font UnitFont = Ui.Sans(9F);
        private bool _active = true;
        private bool _focused;

        public new event EventHandler TextChanged;

        public new string Text
        {
            get { return Inner.Text; }
            set { Inner.Text = value; }
        }

        public ValueField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = C.FieldBg;
            Inner = new TextBox();
            Inner.BorderStyle = BorderStyle.None;
            Inner.BackColor = C.FieldBg;
            Inner.ForeColor = C.Parchment;
            Inner.TextAlign = HorizontalAlignment.Center;
            Inner.Font = Ui.Sans(9F);
            Controls.Add(Inner);
            Inner.TextChanged += (s, e) => { if (TextChanged != null) TextChanged(this, EventArgs.Empty); };
            Inner.GotFocus += (s, e) => { _focused = true; Inner.BackColor = C.FieldFocusBg; Invalidate(); };
            Inner.LostFocus += (s, e) => { _focused = false; Inner.BackColor = _active ? C.FieldBg : C.FieldOffBg; Invalidate(); };
        }

        public bool AllowInputWhenInactive;

        public void SetActive(bool active)
        {
            _active = active;
            Inner.Enabled = active || AllowInputWhenInactive;
            Inner.ForeColor = active ? C.Parchment : C.Faint;
            Inner.BackColor = active ? C.FieldBg : C.FieldOffBg;
            Invalidate();
        }

        string IValueField.ValueText
        {
            get { return Text; }
            set { Text = value; }
        }

        event EventHandler IValueField.ValueChanged
        {
            add { TextChanged += value; }
            remove { TextChanged -= value; }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            if (Inner != null)
            {
                int h = Inner.PreferredHeight;
                Inner.SetBounds(9, (Height - h) / 2 + 1, Width - 18, h);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var sp = Parent as SectionPanel;
            if (sp != null) sp.PaintSurface(g, this);
            else g.Clear(BackColor);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            // 精致凹槽底 + 星夜蓝细边，聚焦时亮月金/翠光描边
            Color fill = !_active ? C.FieldOffBg
                        : (_focused ? C.FieldFocusBg : C.FieldBg);
            using (var path = Ui.RoundRect(rect, 5))
            {
                using (var b = new SolidBrush(fill))
                    g.FillPath(b, path);
                Color bcol = (_focused && _active)
                    ? Color.FromArgb(230, C.Accent)
                    : (_active ? C.FieldBorder : Color.FromArgb(52, 62, 88));
                using (var pen = new Pen(bcol, 1f))
                    g.DrawPath(pen, path);
            }
        }
    }

    // 弹出式选项列表：一次列出Todos选项直接点选（替代「点一下跳一个”的循环切换）；点击外部 / Esc Fechar
    public class PickerPopup : Form
    {
        private readonly string[] _items;
        private readonly Action<int> _onPick;
        private readonly int _selected;
        private int _hover;
        private const int RowH = 30;
        private const int PadY = 6;

        public int ItemCount { get { return _items.Length; } }
        public int SelectedIndex { get { return _selected; } }

        public PickerPopup(string[] items, int selected, int width, Action<int> onPick)
        {
            _items = items ?? new string[0];
            _selected = selected;
            _hover = selected;
            _onPick = onPick;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(26, 32, 49);
            ClientSize = new Size(Math.Max(120, width), PadY * 2 + Math.Max(1, _items.Length) * RowH);
            Font = Ui.Sans(9.5F);
        }

        public static PickerPopup ShowAt(Control anchor, string[] items, int selected, int minWidth, Action<int> onPick)
        {
            if (anchor == null || items == null || items.Length == 0) return null;
            int width = Math.Max(anchor.Width, minWidth);
            var pop = new PickerPopup(items, selected, width, onPick);
            Point p = anchor.PointToScreen(new Point(0, anchor.Height + 2));
            var wa = Screen.FromControl(anchor).WorkingArea;
            if (p.Y + pop.Height > wa.Bottom) p.Y = anchor.PointToScreen(Point.Empty).Y - pop.Height - 2;
            if (p.X + pop.Width > wa.Right) p.X = wa.Right - pop.Width;
            if (p.X < wa.Left) p.X = wa.Left;
            pop.Location = p;
            pop.Show(anchor.FindForm());
            pop.Activate();
            return pop;
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Close(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { Close(); return; }
            if (e.KeyCode == Keys.Down) { _hover = Math.Min(_items.Length - 1, _hover + 1); Invalidate(); }
            if (e.KeyCode == Keys.Up) { _hover = Math.Max(0, _hover - 1); Invalidate(); }
            if (e.KeyCode == Keys.Enter) { Pick(_hover); }
        }

        private void Pick(int i)
        {
            if (i < 0 || i >= _items.Length) return;
            var cb = _onPick;
            Close();
            if (cb != null) cb(i);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = (e.Y - PadY) / RowH;
            if (i < 0 || i >= _items.Length) i = -1;
            if (i != _hover) { _hover = i; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_hover != -1) { _hover = -1; Invalidate(); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int i = (e.Y - PadY) / RowH;
            Pick(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Ui.RoundRect(rect, 6))
            {
                using (var b = new SolidBrush(Color.FromArgb(250, 26, 32, 49)))
                    g.FillPath(b, path);
                using (var pen = new Pen(Color.FromArgb(215, C.Gold), 1f))
                    g.DrawPath(pen, path);
            }
            for (int i = 0; i < _items.Length; i++)
            {
                var row = new Rectangle(4, PadY + i * RowH, Width - 9, RowH - 2);
                if (i == _hover)
                {
                    using (var path = Ui.RoundRect(row, 4))
                    using (var b = new SolidBrush(Color.FromArgb(145, 58, 72, 110)))
                        g.FillPath(b, path);
                }
                if (i == _selected)
                {
                    using (var b = new SolidBrush(C.Flame))
                        g.FillRectangle(b, row.X + 2, row.Y + 7, 3, row.Height - 14);
                }
                TextRenderer.DrawText(g, _items[i], Font, new Rectangle(row.X + 14, row.Y, row.Width - 20, row.Height),
                    i == _selected ? C.GoldBright : C.Parchment,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }

    // 选择型控件：显示当前选项，点击弹出完整列表直接点选（ValueText 为选项序号字符串）
    public class ChoiceField : Control, IValueField
    {
        public string[] Options = new string[0];
        private int _index;
        private bool _active = true;
        private bool _hover;

        public event EventHandler ValueChanged;
        public event Action<int> UserPicked;

        public string ValueText
        {
            get { return _index.ToString(CultureInfo.InvariantCulture); }
            set
            {
                int v;
                if (!int.TryParse(value, out v)) return;
                if (v < 0) v = 0;
                if (Options.Length > 0 && v > Options.Length - 1) v = Options.Length - 1;
                if (v == _index) return;
                _index = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        public ChoiceField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = C.FieldBg;
            Cursor = Cursors.Hand;
            Font = Ui.Sans(9F);
        }

        public void SetActive(bool active)
        {
            _active = active;
            Cursor = active ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!_active || Options.Length == 0) return;
            // 一次列出Todos选项直接点选（不再点一下跳一个）
            PickerPopup.ShowAt(this, Options, _index, 150, idx =>
            {
                if (idx < 0 || idx >= Options.Length || idx == _index) return;
                _index = idx;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                if (UserPicked != null) UserPicked(idx);
            });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var sp = Parent as SectionPanel;
            if (sp != null) sp.PaintSurface(g, this);
            else g.Clear(BackColor);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = !_active ? C.FieldOffBg : (_hover ? C.FieldFocusBg : C.FieldBg);
            using (var path = Ui.RoundRect(rect, 5))
            {
                using (var b = new SolidBrush(fill))
                    g.FillPath(b, path);
                Color bcol = !_active ? Color.FromArgb(30, 44, 48)
                            : (_hover ? Color.FromArgb(190, C.Gold) : C.FieldBorder);
                using (var pen = new Pen(bcol, 1f))
                    g.DrawPath(pen, path);
            }
            string disp = (Options.Length > 0 && _index >= 0 && _index < Options.Length)
                ? Options[_index] : _index.ToString(CultureInfo.InvariantCulture);
            Color textColor = _active ? C.Parchment : C.Faint;
            // 文字左对齐、右侧给箭头留 24px：长选项名（如「Afrodite”）不再和箭头叠在一起
            var textRect = new Rectangle(10, 0, Width - 34, Height);
            TextRenderer.DrawText(g, disp, Font, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (_active)
            {
                int cx = Width - 14, cy = Height / 2 - 1;
                using (var b = new SolidBrush(C.Muted))
                    g.FillPolygon(b, new[] { new Point(cx - 4, cy - 2), new Point(cx + 4, cy - 2), new Point(cx, cy + 3) });
            }
        }
    }

    // 方案库选择框：自绘的深色循环选择控件（替代原生 ComboBox——WinForms 开视觉样式后 ComboBox 会忽略 BackColor 变成白块）
    public class SchemeListField : Control
    {
        private readonly List<string> _items = new List<string>();
        private int _index = -1;
        private bool _hover;
        public event EventHandler SelectedChanged;

        public List<string> Items { get { return _items; } }
        public int Count { get { return _items.Count; } }
        public int SelectedIndex
        {
            get { return _index; }
            set
            {
                int v = _items.Count == 0 ? -1 : Math.Max(0, Math.Min(_items.Count - 1, value));
                if (v == _index) return;
                _index = v;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }
        public string SelectedItem
        {
            get { return (_index >= 0 && _index < _items.Count) ? _items[_index] : null; }
        }

        public SchemeListField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = C.FieldBg;
            Cursor = Cursors.Hand;
            Font = Ui.Sans(9F);
        }

        // 整体替换列表：优先选中 select，否则选第 0 项；空列表 = 无选中
        public void SetItems(IEnumerable<string> items, string select)
        {
            _items.Clear();
            if (items != null) _items.AddRange(items);
            int idx = 0;
            if (!string.IsNullOrEmpty(select)) { int f = _items.IndexOf(select); if (f >= 0) idx = f; }
            _index = _items.Count == 0 ? -1 : idx;
            Invalidate();
            if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_items.Count == 0) return;
            // 弹出列表一次列出Todos已存方案，直接点选
            PickerPopup.ShowAt(this, _items.ToArray(), _index, 220, idx =>
            {
                if (idx < 0 || idx >= _items.Count || idx == _index) return;
                _index = idx;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var sp = Parent as SectionPanel;
            if (sp != null) sp.PaintSurface(g, this);
            else g.Clear(BackColor);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            bool empty = _items.Count == 0 || _index < 0;
            using (var path = Ui.RoundRect(rect, 5))
            {
                using (var b = new SolidBrush(empty ? C.FieldOffBg : (_hover ? C.FieldFocusBg : C.FieldBg)))
                    g.FillPath(b, path);
                Color bcol = (!empty && _hover) ? Color.FromArgb(190, C.Gold) : (empty ? Color.FromArgb(30, 44, 48) : C.FieldBorder);
                using (var pen = new Pen(bcol, 1f))
                    g.DrawPath(pen, path);
            }
            string disp = empty ? "(Nenhum plano salvo)" : _items[_index];
            Color textColor = empty ? C.Faint : C.Parchment;
            TextRenderer.DrawText(g, disp, Font, new Rectangle(9, 0, Width - 28, Height), textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (!empty)
            {
                int cx = Width - 13, cy = Height / 2 - 1;
                using (var b = new SolidBrush(C.Muted))
                    g.FillPolygon(b, new[] { new Point(cx - 4, cy - 2), new Point(cx + 4, cy - 2), new Point(cx, cy + 3) });
            }
        }
    }

    // 石板按钮
    public class StoneButton : Button
    {
        private bool _hover;
        private bool _down;

        public StoneButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = Ui.Sans(9.5F);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var sp = Parent as SectionPanel;
            if (InPanel && sp != null)
            {
                sp.PaintSurface(g, this);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            }
            else
            {
                var f = FindForm() as MainForm;
                if (f != null) f.PaintBackdropRegion(g, f.FormOffset(this));
                else g.Clear(C.BgTop);
            }
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            Color top, bottom, text, border;
            if (Primary)
            {
                // 墨利诺厄炽焰琥珀按钮（全界面最高亮度暖色焦点）
                if (_down) { top = Color.FromArgb(206, 94, 34); bottom = Color.FromArgb(158, 62, 20); }
                else if (_hover) { top = Color.FromArgb(255, 180, 98); bottom = Color.FromArgb(238, 120, 44); }
                else { top = Color.FromArgb(252, 152, 66); bottom = Color.FromArgb(212, 94, 32); }
                text = Color.FromArgb(22, 10, 4);
                border = Color.FromArgb(255, 232, 180);
            }
            else if (SidebarNav)
            {
                // 左侧导航按钮：星夜蓝底，悬停泛蓝光，选中左侧炽金竖条 + 轻暖金边框
                if (TabActive)
                {
                    top = Color.FromArgb(52, 60, 92);
                    bottom = Color.FromArgb(38, 46, 72);
                    text = C.GoldBright;
                    border = Color.FromArgb(190, C.Gold);
                }
                else if (_hover)
                {
                    top = Color.FromArgb(44, 52, 80);
                    bottom = Color.FromArgb(34, 41, 64);
                    text = C.Parchment;
                    border = Color.FromArgb(124, 138, 184);
                }
                else
                {
                    top = Color.FromArgb(32, 38, 58);
                    bottom = Color.FromArgb(25, 30, 47);
                    text = C.Muted;
                    border = Color.FromArgb(62, 72, 104);
                }
            }
            else if (TabActive)
            {
                // 翠光激活态（资源分类子页选中 / Salvar plano）：明快巫术翠绿
                if (_down) { top = Color.FromArgb(30, 88, 72); bottom = Color.FromArgb(22, 64, 52); }
                else if (_hover) { top = Color.FromArgb(42, 118, 94); bottom = Color.FromArgb(30, 88, 72); }
                else { top = Color.FromArgb(34, 100, 80); bottom = Color.FromArgb(24, 72, 58); }
                text = C.AccentBright;
                border = Color.FromArgb(215, C.Accent);
            }
            else if (Danger)
            {
                // 危险动作（恢复原版 / Excluir plano）：暖绯红玻璃 + 明亮绯红边
                if (_down) { top = Color.FromArgb(84, 34, 46); bottom = Color.FromArgb(62, 24, 34); }
                else if (_hover) { top = Color.FromArgb(126, 48, 62); bottom = Color.FromArgb(92, 34, 46); }
                else { top = Color.FromArgb(80, 34, 46); bottom = Color.FromArgb(58, 24, 34); }
                text = Color.FromArgb(255, 214, 210);
                border = Color.FromArgb(220, 106, 114);
            }
            else
            {
                // 普通石板按钮：清爽星夜蓝，悬停亮月金边
                if (_down) { top = Color.FromArgb(36, 44, 68); bottom = Color.FromArgb(28, 34, 54); }
                else if (_hover) { top = Color.FromArgb(56, 66, 100); bottom = Color.FromArgb(42, 50, 78); }
                else { top = Color.FromArgb(44, 52, 78); bottom = Color.FromArgb(33, 40, 62); }
                text = C.Parchment;
                border = _hover ? Color.FromArgb(205, C.Gold) : C.PlateBorder;
            }

            int cut = SidebarNav ? 6 : (Height <= 28 ? 5 : 8);
            using (var path = Ui.Chamfer(rect, cut))
            {
                using (var b = new LinearGradientBrush(rect, top, bottom, LinearGradientMode.Vertical))
                    g.FillPath(b, path);
                using (var pen = new Pen(border, TabActive ? 1.35f : 1f))
                    g.DrawPath(pen, path);
            }
            if (Primary)
            {
                using (var pen = new Pen(Color.FromArgb(175, 255, 240, 206), 1.2f))
                    g.DrawLine(pen, cut + 2, 1, Width - cut - 3, 1);
                // 底部暖光微暗边，增强按钮厚重锻金手感
                using (var pen = new Pen(Color.FromArgb(95, 110, 36, 8), 1f))
                    g.DrawLine(pen, cut + 2, Height - 2, Width - cut - 3, Height - 2);
            }
            else if (SidebarNav && TabActive)
            {
                // 左侧竖向炽焰橙-月金渐变指示条
                var bar = new Rectangle(2, 6, 4, Height - 12);
                using (var gb = new LinearGradientBrush(bar, C.GoldBright, C.Flame, LinearGradientMode.Vertical))
                    g.FillRectangle(gb, bar);
            }
            else if (TabActive)
            {
                using (var pen = new Pen(Color.FromArgb(110, 190, 255, 240), 1f))
                    g.DrawLine(pen, cut + 2, 1, Width - cut - 3, 1);
                using (var pen = new Pen(Color.FromArgb(215, C.Accent), 2f))
                    g.DrawLine(pen, 12, Height - 2, Width - 13, Height - 2);
            }
            else if (Danger)
            {
                using (var pen = new Pen(Color.FromArgb(44, 255, 190, 176), 1f))
                    g.DrawLine(pen, cut + 2, 1, Width - cut - 3, 1);
            }
            else if (!SidebarNav)
            {
                using (var pen = new Pen(Color.FromArgb(28, 224, 210, 180), 1f))
                    g.DrawLine(pen, cut + 2, 1, Width - cut - 3, 1);
            }
            if (Focused)
            {
                using (var pen = new Pen(Color.FromArgb(120, C.Gold), 1f))
                using (var path = Ui.Chamfer(rect, cut))
                    g.DrawPath(pen, path);
            }

            if (SidebarNav)
            {
                // 侧栏导航：主标题左对齐 + 右侧胶囊形项数角标
                var txRect = new Rectangle(16, 0, Width - 52, Height);
                TextRenderer.DrawText(g, Text, Font, txRect, text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (!string.IsNullOrEmpty(BadgeText))
                {
                    var pillRc = new Rectangle(Width - 40, (Height - 18) / 2, 28, 18);
                    using (var pp = Ui.RoundRect(pillRc, 9))
                    using (var pb = new SolidBrush(TabActive ? Color.FromArgb(65, C.Gold) : Color.FromArgb(42, 110, 126, 170)))
                        g.FillPath(pb, pp);
                    using (var bf = Ui.Sans(8F, TabActive))
                    {
                        TextRenderer.DrawText(g, BadgeText, bf, pillRc,
                            TabActive ? C.GoldBright : C.Muted,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                }
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        public bool Primary;
        public bool TabActive;   // 页签/分类选中态
        public bool SidebarNav;  // 左侧主导航样式
        public string BadgeText; // 导航右侧小角标
        public bool Danger;      // 危险动作：暗红石板 + 暖红描边
        public bool InPanel;     // true = 放在 SectionPanel 内部，背景取面板表面而非主视觉
    }

    // 面板内文字标签：背景取所属面板的表面，避免透明标签在自绘面板上出现色块
    public class PlateLabel : Control
    {
        public PlateLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = C.PlateTop;
            Font = Ui.Sans(9F);
            ForeColor = C.Parchment;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var sp = Parent as SectionPanel;
            if (sp != null) sp.PaintSurface(g, this);
            else g.Clear(C.BgTop);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    // 状态徽章
    public class StatusChip : Control
    {
        private Color _dot = C.Accent;
        public bool ShowDot = true;
        public Color Dot
        {
            get { return _dot; }
            set { _dot = value; Invalidate(); }
        }

        public StatusChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Font = Ui.Sans(9F);
            BackColor = Color.Transparent;
        }

        // 呼吸点：游戏已连接时圆点缓慢明暗脉动
        private System.Windows.Forms.Timer _pulseTimer;
        private float _phase;
        public bool Pulse
        {
            get { return _pulseTimer != null && _pulseTimer.Enabled; }
            set
            {
                if (value == Pulse) return;
                if (value)
                {
                    if (_pulseTimer == null)
                    {
                        _pulseTimer = new System.Windows.Forms.Timer();
                        _pulseTimer.Interval = 120;
                        _pulseTimer.Tick += (s, e) => { _phase += 0.15f; if (_phase > 6.2832f) _phase -= 6.2832f; Invalidate(); };
                    }
                    _pulseTimer.Start();
                }
                else
                {
                    if (_pulseTimer != null) _pulseTimer.Stop();
                    _phase = 0f;
                    Invalidate();
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _pulseTimer != null) { _pulseTimer.Stop(); _pulseTimer.Dispose(); _pulseTimer = null; }
            base.Dispose(disposing);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var f = FindForm() as MainForm;
            if (f != null) f.PaintBackdropRegion(g, f.FormOffset(this));
            else g.Clear(C.BgTop);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Ui.Chamfer(rect, 6))
            {
                using (var b = new SolidBrush(C.ChipBgA))
                    g.FillPath(b, path);
                using (var pen = new Pen(C.ChipBorderA, 1f))
                    g.DrawPath(pen, path);
            }
            if (ShowDot)
            {
                int a = Pulse ? (int)(140 + 115 * (0.5f + 0.5f * (float)Math.Sin(_phase))) : 255;
                if (a < 0) a = 0; if (a > 255) a = 255;
                using (var b = new SolidBrush(Color.FromArgb(a, _dot)))
                    g.FillEllipse(b, 11, Height / 2 - 3, 6, 6);
            }
            int textX = ShowDot ? 24 : 12;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(textX, 0, Width - textX - 6, Height), C.Parchment,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    // 单行日志条：替代原生多行 TextBox（去掉白色滚动条），只显示最新一条消息
    public class LogStrip : Control
    {
        private string _line = "";
        public string Line
        {
            get { return _line; }
            set { _line = value ?? ""; Invalidate(); }
        }
        public LogStrip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Font = Ui.Sans(9F);
            BackColor = C.LogBg;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var f = FindForm() as MainForm;
            if (f != null) f.PaintBackdropRegion(g, f.FormOffset(this));
            else g.Clear(C.BgTop);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Ui.RoundRect(rect, 6))
            {
                using (var b = new SolidBrush(C.LogBg))
                    g.FillPath(b, path);
                using (var pen = new Pen(Color.FromArgb(150, C.PlateBorder), 1f))
                    g.DrawPath(pen, path);
            }
            using (var b = new SolidBrush(Color.FromArgb(200, C.Accent)))
                g.FillPolygon(b, new[] { new Point(14, Height / 2 - 4), new Point(18, Height / 2), new Point(14, Height / 2 + 4), new Point(10, Height / 2) });
            string text = string.IsNullOrEmpty(_line) ? "(Nenhum registro)" : _line;
            Color c = string.IsNullOrEmpty(_line) ? C.Faint : Color.FromArgb(186, 208, 200);
            TextRenderer.DrawText(g, text, Font, new Rectangle(26, 0, Width - 40, Height), c,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    // 自绘深色标题栏（窗体改为无边框）：部分机器上 DWM 深色标题栏不生效，统一自绘保证观感一致
    public class TitleBar : Control
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 2;
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private bool _hoverMin, _hoverClose;
        private Rectangle _rcMin, _rcClose;
        public bool ShowMinimize = true;

        public TitleBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = C.BgTop;
            Font = Ui.Sans(9F);
        }

        private void LayoutButtons()
        {
            _rcClose = new Rectangle(Width - 46, 0, 46, Height);
            _rcMin = ShowMinimize ? new Rectangle(Width - 92, 0, 46, Height) : Rectangle.Empty;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hm = ShowMinimize && _rcMin.Contains(e.Location), hc = _rcClose.Contains(e.Location);
            if (hm != _hoverMin || hc != _hoverClose) { _hoverMin = hm; _hoverClose = hc; Invalidate(); }
            Cursor = (hm || hc) ? Cursors.Hand : Cursors.Default;
        }
        protected override void OnMouseLeave(EventArgs e) { _hoverMin = _hoverClose = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var f = FindForm();
            if (f == null) return;
            if (_rcClose.Contains(e.Location)) { f.Close(); return; }
            if (ShowMinimize && _rcMin.Contains(e.Location)) { f.WindowState = FormWindowState.Minimized; return; }
            // 其余区域：交给系统当作标题栏拖动
            ReleaseCapture();
            SendMessage(f.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            LayoutButtons();
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var f = FindForm() as MainForm;
            if (f != null) f.PaintBackdropRegion(g, f.FormOffset(this));
            else g.Clear(C.BgTop);
            using (var b = new SolidBrush(Color.FromArgb(228, 18, 22, 35)))
                g.FillRectangle(b, ClientRectangle);
            using (var pen = new Pen(Color.FromArgb(125, C.GoldDim), 1f))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            try
            {
                var ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) { g.DrawIcon(ic, new Rectangle(12, (Height - 16) / 2, 16, 16)); ic.Dispose(); }
            }
            catch { }
            var ownerForm = FindForm();
            TextRenderer.DrawText(g, ownerForm != null ? ownerForm.Text : "", Font, new Rectangle(36, 0, Width - 140, Height), C.Gold,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            // 最小化（横线）
            if (ShowMinimize)
            {
                if (_hoverMin)
                    using (var b = new SolidBrush(Color.FromArgb(60, C.Gold)))
                        g.FillRectangle(b, _rcMin);
                using (var pen = new Pen(_hoverMin ? C.GoldBright : C.Muted, 1.4f))
                    g.DrawLine(pen, _rcMin.X + 17, _rcMin.Y + Height / 2, _rcMin.X + 29, _rcMin.Y + Height / 2);
            }
            // Fechar（叉）
            if (_hoverClose)
                using (var b = new SolidBrush(Color.FromArgb(206, 176, 64, 56)))
                    g.FillRectangle(b, _rcClose);
            using (var pen = new Pen(_hoverClose ? Color.White : C.Muted, 1.4f))
            {
                int cx = _rcClose.X + _rcClose.Width / 2, cy = _rcClose.Y + _rcClose.Height / 2;
                g.DrawLine(pen, cx - 5, cy - 5, cx + 5, cy + 5);
                g.DrawLine(pen, cx + 5, cy - 5, cx - 5, cy + 5);
            }
            using (var pen = new Pen(Color.FromArgb(100, C.SidebarLine), 1f))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    public class WishEntry
    {
        public int Index;
        public string Trait;
        public string Name;
        public string God;
        public string Effect;
    }

    // 自绘心愿祝福列表：深色星夜蓝底 + 细暗金滚动条（显示 编号 | 神明 | 祝福名 | 1级效果）
    public class WishListView : Control
    {
        private List<WishEntry> _items = new List<WishEntry>();
        private int _selected = -1;
        private int _hover = -1;
        private int _scrollY;
        private bool _draggingThumb;
        private int _dragOffsetY;
        private const int RowH = 34;
        private const int BarW = 10;
        private static readonly Font EffFont = Ui.Sans(8.8F);

        public event EventHandler ItemActivated;
        public event EventHandler SelectionChanged;
        public WishEntry SelectedEntry { get { return (_selected >= 0 && _selected < _items.Count) ? _items[_selected] : null; } }

        public WishListView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Font = Ui.Sans(9.5F);
            BackColor = C.FieldBg;
            Cursor = Cursors.Hand;
        }

        public void SetItems(List<WishEntry> items)
        {
            _items = items ?? new List<WishEntry>();
            _selected = _items.Count > 0 ? 0 : -1;
            _hover = -1;
            _scrollY = 0;
            Invalidate();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        private int MaxScroll { get { return Math.Max(0, _items.Count * RowH - (Height - 4)); } }

        private Rectangle GetThumbRect()
        {
            int contentH = _items.Count * RowH;
            int viewH = Height - 4;
            if (contentH <= viewH || viewH <= 20) return Rectangle.Empty;
            int trackH = viewH - 6;
            int thumbH = Math.Max(28, (int)((long)trackH * viewH / contentH));
            int maxY = trackH - thumbH;
            int ty = MaxScroll > 0 ? (int)((long)_scrollY * maxY / MaxScroll) : 0;
            return new Rectangle(Width - BarW - 3, 5 + ty, BarW - 2, thumbH);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int next = Math.Max(0, Math.Min(MaxScroll, _scrollY - (e.Delta / 120) * RowH * 3));
            if (next != _scrollY) { _scrollY = next; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            var thumb = GetThumbRect();
            if (!thumb.IsEmpty && e.X >= Width - BarW - 6)
            {
                if (thumb.Contains(e.Location))
                {
                    _draggingThumb = true;
                    _dragOffsetY = e.Y - thumb.Y;
                }
                else
                {
                    int trackH = (Height - 10) - thumb.Height;
                    if (trackH > 0)
                    {
                        float ratio = Math.Max(0f, Math.Min(1f, (float)(e.Y - 5 - thumb.Height / 2) / trackH));
                        _scrollY = (int)(ratio * MaxScroll);
                        Invalidate();
                    }
                }
                return;
            }
            int idx = (e.Y - 2 + _scrollY) / RowH;
            if (idx >= 0 && idx < _items.Count)
            {
                _selected = idx;
                Invalidate();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingThumb)
            {
                var thumb = GetThumbRect();
                int trackH = (Height - 10) - thumb.Height;
                if (trackH > 0)
                {
                    float ratio = Math.Max(0f, Math.Min(1f, (float)(e.Y - _dragOffsetY - 5) / trackH));
                    _scrollY = (int)(ratio * MaxScroll);
                    Invalidate();
                }
                return;
            }
            int idx = (e.X < Width - BarW - 6) ? (e.Y - 2 + _scrollY) / RowH : -1;
            if (idx < 0 || idx >= _items.Count) idx = -1;
            if (idx != _hover) { _hover = idx; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e) { _draggingThumb = false; base.OnMouseUp(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (_selected >= 0 && _selected < _items.Count && ItemActivated != null)
                ItemActivated(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Ui.RoundRect(rect, 6))
            using (var b = new SolidBrush(C.FieldBg))
                g.FillPath(b, path);

            var inner = new Rectangle(2, 2, Width - BarW - 8, Height - 4);
            var st = g.Save();
            g.SetClip(inner);
            int first = Math.Max(0, _scrollY / RowH);
            int last = Math.Min(_items.Count - 1, (_scrollY + inner.Height) / RowH + 1);
            for (int i = first; i <= last; i++)
            {
                var we = _items[i];
                int y = 2 + i * RowH - _scrollY;
                var row = new Rectangle(2, y, inner.Width, RowH);
                bool sel = (i == _selected);
                bool hov = (i == _hover);
                Color bg = sel ? Color.FromArgb(52, 68, 108) : (hov ? Color.FromArgb(34, 43, 68) : (i % 2 == 0 ? C.FieldBg : Color.FromArgb(22, 27, 42)));
                using (var b = new SolidBrush(bg)) g.FillRectangle(b, row);
                if (sel)
                    using (var b = new SolidBrush(C.Flame)) g.FillRectangle(b, row.X + 2, row.Y + 4, 3, row.Height - 8);
                TextRenderer.DrawText(g, we.Index.ToString(CultureInfo.InvariantCulture), Font, new Rectangle(row.X + 12, row.Y, 38, row.Height), C.GoldBright,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, we.God, Font, new Rectangle(row.X + 52, row.Y, 82, row.Height), C.Accent,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, we.Name, Font, new Rectangle(row.X + 138, row.Y, 108, row.Height), C.Parchment,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                if (!string.IsNullOrEmpty(we.Effect))
                {
                    TextRenderer.DrawText(g, we.Effect, EffFont, new Rectangle(row.X + 250, row.Y, row.Width - 260, row.Height), sel ? C.Parchment : C.Muted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
            }
            g.Restore(st);

            // 自绘深色细滚动条
            var thumb = GetThumbRect();
            if (!thumb.IsEmpty)
            {
                var track = new Rectangle(Width - BarW - 3, 5, BarW - 2, Height - 10);
                using (var tp = Ui.RoundRect(track, 4))
                using (var b = new SolidBrush(Color.FromArgb(26, 32, 50)))
                    g.FillPath(b, tp);
                using (var thp = Ui.RoundRect(thumb, 4))
                using (var b = new SolidBrush(_draggingThumb ? C.Gold : Color.FromArgb(98, 114, 156)))
                    g.FillPath(b, thp);
            }
            using (var path = Ui.RoundRect(rect, 6))
            using (var pen = new Pen(C.FieldBorder, 1f))
                g.DrawPath(pen, path);
        }
    }

    // 自绘深色阅读器：用于「Instruções”弹窗，支持滚轮与深色细滚动条，彻底告别原生白滚动条
    public class DarkTextViewer : Control
    {
        private readonly List<string> _lines = new List<string>();
        private readonly List<bool> _isHeading = new List<bool>();
        private int _scrollY;
        private bool _draggingThumb;
        private int _dragOffsetY;
        private const int LineH = 24;
        private const int BarW = 10;
        private static readonly Font BodyFont = Ui.Sans(9.8F);
        private static readonly Font HeadFont = Ui.Sans(10.5F, true);

        public DarkTextViewer()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = C.LogBg;
        }

        public void SetText(string raw)
        {
            _lines.Clear();
            _isHeading.Clear();
            int maxW = Math.Max(200, Width - BarW - 40);
            string[] paras = (raw ?? "").Replace("\r\n", "\n").Split('\n');
            using (var bmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bmp))
            {
                foreach (var p in paras)
                {
                    if (p.Length == 0) { _lines.Add(""); _isHeading.Add(false); continue; }
                    bool head = p.StartsWith("【") && p.EndsWith("】");
                    Font f = head ? HeadFont : BodyFont;
                    string rem = p;
                    while (rem.Length > 0)
                    {
                        int fit = rem.Length;
                        while (fit > 1 && TextRenderer.MeasureText(g, rem.Substring(0, fit), f, new Size(int.MaxValue, LineH), TextFormatFlags.NoPadding).Width > maxW)
                            fit--;
                        _lines.Add(rem.Substring(0, fit));
                        _isHeading.Add(head);
                        rem = rem.Substring(fit);
                    }
                }
            }
            _scrollY = 0;
            Invalidate();
        }

        private int MaxScroll { get { return Math.Max(0, _lines.Count * LineH + 20 - Height); } }

        private Rectangle GetThumbRect()
        {
            int contentH = _lines.Count * LineH + 20;
            int viewH = Height - 4;
            if (contentH <= viewH || viewH <= 20) return Rectangle.Empty;
            int trackH = viewH - 6;
            int thumbH = Math.Max(32, (int)((long)trackH * viewH / contentH));
            int maxY = trackH - thumbH;
            int ty = MaxScroll > 0 ? (int)((long)_scrollY * maxY / MaxScroll) : 0;
            return new Rectangle(Width - BarW - 3, 5 + ty, BarW - 2, thumbH);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int next = Math.Max(0, Math.Min(MaxScroll, _scrollY - (e.Delta / 120) * LineH * 3));
            if (next != _scrollY) { _scrollY = next; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            var thumb = GetThumbRect();
            if (!thumb.IsEmpty && e.X >= Width - BarW - 6)
            {
                if (thumb.Contains(e.Location)) { _draggingThumb = true; _dragOffsetY = e.Y - thumb.Y; }
                else
                {
                    int trackH = (Height - 10) - thumb.Height;
                    if (trackH > 0)
                    {
                        float ratio = Math.Max(0f, Math.Min(1f, (float)(e.Y - 5 - thumb.Height / 2) / trackH));
                        _scrollY = (int)(ratio * MaxScroll);
                        Invalidate();
                    }
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_draggingThumb) return;
            var thumb = GetThumbRect();
            int trackH = (Height - 10) - thumb.Height;
            if (trackH > 0)
            {
                float ratio = Math.Max(0f, Math.Min(1f, (float)(e.Y - _dragOffsetY - 5) / trackH));
                _scrollY = (int)(ratio * MaxScroll);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) { _draggingThumb = false; base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Ui.RoundRect(rect, 6))
            using (var b = new SolidBrush(C.LogBg))
                g.FillPath(b, path);

            var inner = new Rectangle(14, 10, Width - BarW - 28, Height - 20);
            var st = g.Save();
            g.SetClip(inner);
            for (int i = 0; i < _lines.Count; i++)
            {
                int y = 10 + i * LineH - _scrollY;
                if (y + LineH < 0 || y > Height) continue;
                bool head = _isHeading[i];
                TextRenderer.DrawText(g, _lines[i], head ? HeadFont : BodyFont,
                    new Rectangle(14, y, inner.Width, LineH), head ? C.GoldBright : C.Parchment,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            g.Restore(st);

            var thumb = GetThumbRect();
            if (!thumb.IsEmpty)
            {
                var track = new Rectangle(Width - BarW - 3, 5, BarW - 2, Height - 10);
                using (var tp = Ui.RoundRect(track, 4))
                using (var b = new SolidBrush(Color.FromArgb(26, 32, 50)))
                    g.FillPath(b, tp);
                using (var thp = Ui.RoundRect(thumb, 4))
                using (var b = new SolidBrush(_draggingThumb ? C.Gold : Color.FromArgb(98, 114, 156)))
                    g.FillPath(b, thp);
            }
            using (var path = Ui.RoundRect(rect, 6))
            using (var pen = new Pen(C.FieldBorder, 1f))
                g.DrawPath(pen, path);
        }
    }

    // ===================== 主窗体 =====================

    public class MainForm : Form
    {
        public const int CapH = 36;   // 自绘标题栏高度
        private readonly TitleBar _titleBar = new TitleBar();
        private readonly Label _status = new Label();
        private readonly Label _tip = new Label();
        private readonly LogStrip _logStrip = new LogStrip();
        private readonly StatusChip _chipRun = new StatusChip();
        private readonly StatusChip _chipDate = new StatusChip();
        private Image _bg;
        private Image _hero;

        private System.Windows.Forms.Timer _liveTimer;
        private Process _gameProc;
        private bool _uiReady;
        private SectionPanel _godPanel;
        private string _lastGodConflictLog = "";
        private DateTime _lastResMulHint = DateTime.MinValue;
        private bool _pushing;
        private bool _syncingResources;   // 游戏快照回填Detalhes dos recursos时置 true，避免反触发 MODLive 推送
        private bool _hasLiveResSnapshot; // 是否已收到过游戏内实时资源快照（[MODRES]）
        private readonly Dictionary<string, string> _resSnapshotValues = new Dictionary<string, string>();
        private Dictionary<string, string> _lastPushed = new Dictionary<string, string>();
        private readonly List<TabDef> _tabs = new List<TabDef>();
        private readonly Dictionary<string, SectionPanel> _sectionByGroup = new Dictionary<string, SectionPanel>();
        private readonly Dictionary<string, List<SectionPanel>> _tabPanels = new Dictionary<string, List<SectionPanel>>();
        private string _activeTab = "combat";
        // Detalhes dos recursos页（第 4 页签）：7 个分类子页，面板位置固定、同一时间只显示一个
        private string _resCat = "rl_cur";
        private readonly Dictionary<string, StoneButton> _resCatButtons = new Dictionary<string, StoneButton>();
        private static readonly string[][] ResCats = new string[][]
        {
            new string[] { "rl_cur", "Moedas e materiais" }, new string[] { "rl_gift", "Presentes" }, new string[] { "rl_seed", "Sementes" },
            new string[] { "rl_plant", "Plantas" }, new string[] { "rl_ore", "Minérios" }, new string[] { "rl_fish", "Peixes" }, new string[] { "rl_boss", "Itens de chefes" },
        };

        // v1.6 方案库 / 心愿祝福
        private const int SchemeMax = 5;
        private const int MaxWishSlots = 5;
        private TextBox _schemeName;
        private SchemeListField _schemeList;
        private SectionPanel _schemePanel;
        private PlateLabel _wishSummary;
        private List<WishEntry> _wishEntries;
        private Dictionary<int, string> _wishNameByIndex;

        private class TabDef
        {
            public string Key;
            public string Title;
            public StoneButton Button;
            public List<SectionPanel> Panels = new List<SectionPanel>();
        }

        // 游戏内手动热键（备用手段，与 Lua 侧 MODHKItems 一一对应；启动器实时推送已改用 MODLive.lua 文件通道）
        // 注意：引擎禁止调试热键使用 W/A/S/D 主键；Alt 组合键无法被合成输入匹配
        // 布局常量（双栏宽屏：左 244 侧边控制栏 + 右 916 内容区 = 1160 × 840）
        private const int SideW = 244;
        private const int PanelX = 262;
        private const int PanelW = 880;
        private const int ColRelX1 = 18;
        private const int ColRelX2 = 452;
        private const int RowRelTop = 44;
        private const int RowH = 31;
        // 倍率类数值：输入框右侧显示 × 单位
        private static readonly HashSet<string> MultUnitKeys = new HashSet<string> { "damageX4", "resourceX3", "moveSpeed", "attackSpeed", "keepsakeX8", "gameSpeed", "enemyDamage", "enemyHp", "enemySpeed" };
        private const int NumLabelW = 246;
        private const int NumBoxOffset = 304;
        private const int NumBoxW = 100;   // 容得下「Afrodite”这类长选项名

        public MainForm()
        {
            Text = Program.AppName;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;   // 自绘深色标题栏（见 TitleBar）
            MaximizeBox = false;
            ClientSize = new Size(1160, 804 + CapH);
            BackColor = C.BgTop;
            ForeColor = C.Parchment;
            Font = Ui.Sans(9.5F);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { Icon = SystemIcons.Application; }
            try { if (File.Exists(Program.BgPath)) _bg = Image.FromFile(Program.BgPath); }
            catch { _bg = null; }
            try { if (File.Exists(Program.HeroPath)) _hero = Image.FromFile(Program.HeroPath); }
            catch { _hero = null; }

            BuildHeader();
            BuildTabs();
            BuildSections();
            BuildResTabs();
            BuildWishControls();
            BuildSchemePanel();
            SwitchTab(_activeTab);
            BuildButtons();
            BuildLogArea();

            // 自绘标题栏：放在最上层，其余控件整体下移 CapH（内容区坐标保持 0..804）
            _titleBar.SetBounds(0, 0, ClientSize.Width, CapH);
            Controls.Add(_titleBar);
            foreach (Control c in Controls)
            {
                if (c != _titleBar) c.Top += CapH;
            }
            _titleBar.BringToFront();

            // 规则：每次打开启动器都从初始数值开始，不读取上次保存的配置（也不从已安装脚本回填）；
            // 想要效果由用户当场手动修改。launcher.cfg 仅用作同步写回初始值。
            ResetToDefaults();
            SaveConfig();

            _liveTimer = new System.Windows.Forms.Timer();
            _liveTimer.Interval = 700;
            _liveTimer.Tick += (s, e) => { _liveTimer.Stop(); TryLiveApply(false); };
            // 运行状态徽章定时刷新（游戏启动/退出后即时更新）
            var stateTimer = new System.Windows.Forms.Timer();
            stateTimer.Interval = 2000;
            stateTimer.Tick += (s, e) =>
            {
                if (_uiReady) RefreshMode();
                // 游戏速度走进程内注入：游戏启动后自动挂接，数值改动随时写入
                SpeedHack.ApplyToGame(GetSpeedValue());
                // 引擎预算阈值提升：与速度无关，游戏在跑就确认已写入
                BudgetPatch.Ensure();
            };
            stateTimer.Start();
            foreach (var it in Program.Items)
            {
                it.Check.CheckedChanged += (s, e) => OnAnyChange();
                if (it.Numeric) it.Value.ValueChanged += (s, e) => OnAnyChange();
            }
            // 祈愿神明防呆（只在玩家亲手点开关/点下拉时联动，不影响预设批量赋值）：
            // 下拉选神自动开开关、选「Não especificar”自动关开关；开关打开时若还是「Não especificar”则恢复上次选的神
            var wishItem = Program.Items.Find(x => x.Key == "wishGod");
            if (wishItem != null && wishItem.Value is ChoiceField && wishItem.Check != null)
            {
                int initW;
                if (int.TryParse(wishItem.Value.ValueText, out initW) && initW >= 1) _lastWishGod = initW;
                var wishChoice = (ChoiceField)wishItem.Value;
                wishChoice.UserPicked += idx =>
                {
                    if (idx >= 1) { _lastWishGod = idx; wishItem.Check.Checked = true; }
                    else wishItem.Check.Checked = false;
                };
                wishItem.Check.UserToggled += (s, e) =>
                {
                    if (wishItem.Check.Checked)
                    {
                        int cur;
                        if (!int.TryParse(wishItem.Value.ValueText, out cur) || cur <= 0)
                            wishItem.Value.ValueText = _lastWishGod.ToString(CultureInfo.InvariantCulture);
                    }
                };
            }
            _uiReady = true;
            UpdateGodPanelHint();
            _lastPushed = CaptureCurrentState();

            // 单控制源原则：启动器打开时不自动把默认初始值强推进正在运行的游戏，
            // 只在玩家实际改值或点推送按钮后才写入实时通道。
            if (IsLiveMode())
            {
                Log("Jogo em execução: as configurações atuais serão mantidas até você alterar uma opção. As mudanças serão sincronizadas em cerca de 1–2 segundos.");
            }

            RefreshMode();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (_backdropCache != null) { _backdropCache.Dispose(); _backdropCache = null; }
            if (_bg != null) { _bg.Dispose(); _bg = null; }
            if (_hero != null) { _hero.Dispose(); _hero = null; }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                // 深色标题栏（Win10 1809+ / Win11）：20 = 新属性，19 = 旧属性；系统不支持时调用无害失败
                int on = 1;
                DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int));
                DwmSetWindowAttribute(Handle, 19, ref on, sizeof(int));
            }
            catch { }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            DrawBackdrop(e.Graphics);
        }

        // 主视觉 + 左侧控制栏底板 + 魔法阵辉光（窗体坐标系）
        private Bitmap _backdropCache;

        private void DrawBackdrop(Graphics g)
        {
            if (_backdropCache == null || _backdropCache.Width != Width || _backdropCache.Height != Height)
            {
                if (_backdropCache != null) { _backdropCache.Dispose(); _backdropCache = null; }
                _backdropCache = new Bitmap(Math.Max(1, Width), Math.Max(1, Height));
                using (var bg = Graphics.FromImage(_backdropCache))
                {
                    bg.SmoothingMode = SmoothingMode.AntiAlias;
                    bg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    bg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    DrawBackdropDirect(bg);
                }
            }
            g.DrawImageUnscaled(_backdropCache, 0, 0);
        }

        private void DrawBackdropDirect(Graphics g)
        {
            var rect = ClientRectangle;
            using (var b = new LinearGradientBrush(rect, C.BgTop, C.BgBottom, LinearGradientMode.Vertical))
                g.FillRectangle(b, rect);

            // 右侧主内容区铺官方高清月轮法阵主视觉（星夜蓝半透柔化，保留月轮翠光与魔法氛围，不再死黑）
            var mainRect = new Rectangle(SideW, CapH, Width - SideW, Height - CapH);
            if (_bg != null)
            {
                var st = g.Save();
                g.SetClip(mainRect);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float scale = Math.Max((float)mainRect.Width / _bg.Width, (float)mainRect.Height / _bg.Height) * 1.06f;
                float iw = _bg.Width * scale, ih = _bg.Height * scale;
                float x = mainRect.X + (mainRect.Width - iw) * 0.5f;
                float y = mainRect.Y + (mainRect.Height - ih) * 0.42f;
                g.DrawImage(_bg, new RectangleF(x, y, iw, ih));
                // 适度星夜靛蓝柔雾遮罩（168/208）：明朗通透，底图魔法光环隐约可见但不喧宾夺主
                using (var dark = new LinearGradientBrush(mainRect,
                    Color.FromArgb(166, 20, 26, 42), Color.FromArgb(206, 14, 18, 32), LinearGradientMode.Vertical))
                    g.FillRectangle(dark, mainRect);
                // 右上翠光月华 + 左下暖琥珀环境光
                Ui.Glow(g, new PointF(Width - 70f, CapH + 55f), 360f, Color.FromArgb(38, 86, 236, 184));
                Ui.Glow(g, new PointF(SideW + 140f, Height - 50f), 340f, Color.FromArgb(26, 244, 128, 52));
                g.Restore(st);
            }
            else
            {
                Ui.Glow(g, new PointF(SideW + 220f, 140f), 420f, Color.FromArgb(36, 86, 236, 184));
                Ui.Glow(g, new PointF(Width - 140f, Height - 80f), 420f, Color.FromArgb(26, 244, 128, 52));
            }

            // 左侧常驻侧边栏（清爽星夜靛蓝底）
            var sideRect = new Rectangle(0, CapH, SideW, Height - CapH);
            using (var sb = new LinearGradientBrush(sideRect, Color.FromArgb(30, 36, 56), Color.FromArgb(17, 21, 35), LinearGradientMode.Vertical))
                g.FillRectangle(sb, sideRect);

            // 左侧栏顶部艺术封面（182px 高：上半 0..92 清晰明亮露出墨利诺厄脸部与月冠，下半柔和羽化融入侧栏）
            Image art = _hero ?? _bg;
            if (art != null)
            {
                var heroRect = new Rectangle(0, CapH, SideW, 182);
                var st = g.Save();
                g.SetClip(heroRect);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                if (_hero != null)
                {
                    float hs = (float)heroRect.Width / _hero.Width * 1.12f;
                    float hw = _hero.Width * hs, hh = _hero.Height * hs;
                    float hx = (heroRect.Width - hw) * 0.45f;
                    float hy = heroRect.Y - hh * 0.145f;
                    g.DrawImage(_hero, new RectangleF(hx, hy, hw, hh));
                }
                else
                {
                    float hs = Math.Max((float)heroRect.Width / (_bg.Width * 0.45f), (float)heroRect.Height / (_bg.Height * 0.65f));
                    float hw = _bg.Width * hs, hh = _bg.Height * hs;
                    float hx = (heroRect.Width - hw) * 0.5f;
                    float hy = heroRect.Y - hh * 0.08f;
                    g.DrawImage(_bg, new RectangleF(hx, hy, hw, hh));
                }
                // 上半全透保主角明亮清晰，下半平滑过渡到侧栏星夜蓝
                using (var fade = new LinearGradientBrush(heroRect, Color.Transparent, Color.FromArgb(255, 27, 33, 52), LinearGradientMode.Vertical))
                {
                    var cb = new ColorBlend();
                    cb.Colors = new Color[] {
                        Color.FromArgb(8, 22, 28, 46),
                        Color.FromArgb(20, 22, 28, 46),
                        Color.FromArgb(200, 25, 31, 49),
                        Color.FromArgb(252, 27, 33, 52)
                    };
                    cb.Positions = new float[] { 0f, 0.36f, 0.65f, 1f };
                    fade.InterpolationColors = cb;
                    g.FillRectangle(fade, heroRect);
                }
                g.Restore(st);
            }

            // 侧栏品牌字（必须用 GDI+ DrawString，才能响应 PaintBackdropRegion 的 TranslateTransform）
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var bf = Ui.BrandSerif(17.5F))
            using (var sbSh = new SolidBrush(Color.FromArgb(220, 0, 0, 0)))
            using (var sbMain = new SolidBrush(C.GoldBright))
            {
                g.DrawString("HADES II", bf, sbSh, 17f, CapH + 74f);
                g.DrawString("HADES II", bf, sbMain, 16f, CapH + 72f);
            }
            using (var sf0 = Ui.Sans(9.5F, true))
            using (var sbSh = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
            using (var sbMain = new SolidBrush(C.Parchment))
            {
                g.DrawString("Inicializador de MODs Personalizados do Xiaoyu", sf0, sbSh, 18f, CapH + 104f);
                g.DrawString("Inicializador de MODs Personalizados do Xiaoyu", sf0, sbMain, 17f, CapH + 103f);
            }

            // 侧栏与主内容区的细竖分割线（顶部炽金流光渐弱到紫灰）
            using (var pen = new Pen(C.SidebarLine, 1f))
                g.DrawLine(pen, SideW - 1, CapH, SideW - 1, Height);
            using (var pen = new Pen(Color.FromArgb(145, C.Gold), 1f))
                g.DrawLine(pen, SideW - 1, CapH, SideW - 1, CapH + 182);

            // 侧栏内部分区细金线
            using (var pen = new Pen(Color.FromArgb(72, C.GoldDim), 1f))
            {
                g.DrawLine(pen, 16, CapH + 182, SideW - 16, CapH + 182);
                g.DrawLine(pen, 16, CapH + 382, SideW - 16, CapH + 382);
                g.DrawLine(pen, 16, CapH + 548, SideW - 16, CapH + 548);
            }

            // 侧栏分区小标题 + CTA 上方极简注脚（Todos用 GDI+ DrawString）
            using (var sf = Ui.Sans(8.2F, true))
            using (var sb = new SolidBrush(C.Gold))
            {
                g.DrawString("Categorias", sf, sb, 18f, CapH + 191f);
                g.DrawString("Predefinições rápidas", sf, sb, 18f, CapH + 391f);
                g.DrawString("Ações rápidas", sf, sb, 18f, CapH + 557f);
            }
            using (var ff = Ui.Sans(8.2F))
            using (var sb = new SolidBrush(C.Faint))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Sincronização em tempo real · arquivos originais podem ser restaurados", ff, sb, new RectangleF(16f, CapH + 714f, SideW - 32f, 18f), fmt);
            }

            // 窗体最外圈微金紫细边框
            using (var pen = new Pen(Color.FromArgb(120, C.PlateBorder), 1f))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        // 把主视觉画进任意控件坐标系（供自绘控件合成背景）
        public void PaintBackdropRegion(Graphics g, Point offsetInForm)
        {
            var state = g.Save();
            g.TranslateTransform(-offsetInForm.X, -offsetInForm.Y);
            DrawBackdrop(g);
            g.Restore(state);
        }

        public Point FormOffset(Control c)
        {
            return PointToClient(c.PointToScreen(Point.Empty));
        }

        private void BuildHeader()
        {
            // 版本 + 更新日期徽章（置侧栏品牌字正下方，不遮挡人物脸部）
            _chipDate.Text = "v1.8.2 · 2026-12-25";
            _chipDate.ShowDot = false;
            _chipDate.SetBounds(16, 127, SideW - 32, 22);
            _chipDate.BackColor = Color.Transparent;
            Controls.Add(_chipDate);

            // 运行状态芯片（实时呼吸灯）
            _chipRun.SetBounds(16, 153, SideW - 32, 22);
            _chipRun.BackColor = Color.Transparent;
            Controls.Add(_chipRun);
            _chipDate.BringToFront();
            _chipRun.BringToFront();

            // 右侧顶部精简提示条 + Instruções按钮
            _tip.Text = "Ao abrir, os valores voltam ao padrão original (as alterações anteriores não são salvas); mudanças durante o jogo são aplicadas em tempo real.";
            _tip.SetBounds(PanelX + 4, 15, 740, 20);
            _tip.Font = Ui.Sans(9F);
            _tip.ForeColor = C.Muted;
            _tip.BackColor = Color.Transparent;
            Controls.Add(_tip);

            var bHelp = new StoneButton();
            bHelp.Text = "Instruções";
            bHelp.Font = Ui.Sans(9F);
            bHelp.SetBounds(PanelX + PanelW - 96, 10, 96, 28);
            bHelp.Click += (s, e) => ShowHelp();
            Controls.Add(bHelp);
        }

        private void BuildTabs()
        {
            AddTab("combat", "Combate e sobrevivência");
            AddTab("boon", "Bênçãos e deuses");
            AddTab("res", "Recursos e reescolhas");
            AddTab("reslist", "Detalhes dos recursos");
            string[] badges = { "22", "23", "14", "97" };
            int y = 212;
            for (int i = 0; i < _tabs.Count; i++)
            {
                var t = _tabs[i];
                var b = new StoneButton();
                b.Text = t.Title;
                b.SidebarNav = true;
                b.BadgeText = badges[i];
                b.Font = Ui.Sans(10F, true);
                b.SetBounds(16, y, SideW - 32, 36);
                string key = t.Key;
                b.Click += (s, e) => SwitchTab(key);
                Controls.Add(b);
                t.Button = b;
                y += 40;
            }
        }

        private void AddTab(string key, string title)
        {
            var t = new TabDef();
            t.Key = key;
            t.Title = title;
            _tabs.Add(t);
            _tabPanels[key] = t.Panels;
        }

        private SectionPanel MakeSection(string tabKey, string group, string title, string count, int y, int height)
        {
            var sec = new SectionPanel();
            sec.Title = title;
            sec.Count = count;
            sec.GroupKey = group;
            sec.SetBounds(PanelX, y, PanelW, height);
            Controls.Add(sec);
            _sectionByGroup[group] = sec;
            List<SectionPanel> list;
            if (_tabPanels.TryGetValue(tabKey, out list)) list.Add(sec);
            return sec;
        }

        private void SwitchTab(string key)
        {
            _activeTab = key;
            foreach (var t in _tabs)
            {
                bool on = t.Key == key;
                if (t.Button != null)
                {
                    t.Button.TabActive = on;   // 选中页签用青色态，橙色只留给底部主动作
                    t.Button.Primary = false;
                    t.Button.Invalidate();
                }
                foreach (var p in t.Panels)
                {
                    bool vis = on;
                    if (on && t.Key == "reslist") vis = p.GroupKey == _resCat;   // Detalhes dos recursos页只显示当前分类面板
                    p.Visible = vis;
                }
            }
            foreach (var kv in _resCatButtons)
            {
                kv.Value.Visible = key == "reslist";
                kv.Value.TabActive = kv.Key == _resCat;
                kv.Value.Invalidate();
            }
        }

        // Detalhes dos recursos页：切换分类（一次只显示一个分类面板）
        private void ShowResCategory(string key)
        {
            _resCat = key;
            foreach (var kv in _resCatButtons)
            {
                kv.Value.TabActive = kv.Key == key;
                kv.Value.Invalidate();
            }
            List<SectionPanel> list;
            if (_tabPanels.TryGetValue("reslist", out list))
            {
                foreach (var p in list) p.Visible = _activeTab == "reslist" && p.GroupKey == key;
            }
        }

        private void BuildResTabs()
        {
            int x = PanelX;
            int w = 120;
            int gap = 6;
            foreach (var c in ResCats)
            {
                string key = c[0];
                var b = new StoneButton();
                b.Text = c[1];
                b.Font = Ui.Sans(9.5F, true);
                b.SetBounds(x, 46, w, 30);
                b.Click += (s, e) => ShowResCategory(key);
                b.Visible = false;
                Controls.Add(b);
                _resCatButtons[key] = b;
                x += w + gap;
            }
        }

        private void BuildSections()
        {
            // 页签1：Combate e sobrevivência（右侧内容区 y=46..646，留足给底部方案库 y=664..748）
            var numPanel = MakeSection("combat", "num", "Atributos", "12 opções sincronizadas em tempo real + ajuste da velocidade do jogo", 46, 274);
            // 「Restaurar valores”：只把数值项恢复默认（开关不动）
            var bDefault = new StoneButton();
            bDefault.Text = "Restaurar valores";
            bDefault.InPanel = true;
            bDefault.Font = Ui.Sans(8.5F);
            bDefault.SetBounds(668, 7, 78, 24);
            bDefault.Click += (s, e) => { foreach (var it in Program.Items) if (it.Numeric && !it.LiveResource) it.Value.ValueText = it.Default; };
            numPanel.Controls.Add(bDefault);
            MakeSection("combat", "surv",  "Sobrevivência e combate",     "4 opções · efeito imediato",          332, 146);
            MakeSection("combat", "enemy", "Atributos dos inimigos",     "4 opções · aplicadas a novos inimigos e novos danos", 490, 118);
            // 页签2：Bênçãos e deuses
            MakeSection("boon",   "bool", "Bênçãos e mecânicas", "3 opções + 1 método de preenchimento · desativados por padrão", 46, 126);
            _godPanel = MakeSection("boon", "god", "Deus desejado · bloquear deuses", "10 opções · efeito na próxima recompensa de sala", 182, 206);
            MakeSection("boon",   "wish", "Selecionar bênçãos desejadas",   "Digite 1–131 · prioridade quando esse deus oferecer bênçãos", 400, 176);
            // 页签3：Recursos e reescolhas（三大实操面板 + 精简提示，正好填满 46..634）
            var resPanel = MakeSection("res", "res", "Controle de recursos", "4 opções · multiplicador / ouro +N / grátis / desbloqueios", 46, 186);
            resPanel.RowHeight = 34;
            resPanel.FooterWarning = "Aviso: desbloquear tudo é irreversível e pode afetar a experiência da história. Use com cuidado!";
            var rerollPanel = MakeSection("res", "reroll", "Dados do destino · reescolhas", "3 opções · próxima partida ou efeito imediato", 244, 118);
            rerollPanel.RowHeight = 34;
            var campPanel = MakeSection("res", "camp", "Acampamento e melhorias · sem espera", "4 opções · afinidade ilimitada / cultivo instantâneo / pedidos instantâneos / pesca automática", 374, 118);
            campPanel.RowHeight = 34;
            var notes = MakeSection("res", "notes", "Dicas desta página", "", 504, 134);
            notes.Notes.Add("「无限悟性”把悟性上限升至 999 且 0 费自动牌直接激活，可同时装备Todos 25 张阿卡那牌。");
            notes.Notes.Add("「种植秒熟 / 邮购大锅秒成”打开后已种下/下单的也会立刻完成；「自动钓Peixes”一碰即 100% 钓起。");
            notes.Notes.Add("「Ouro +N”改大补差值；精确改任意一项或清零 → 左侧切「Detalhes dos recursos”（实时同步背包，可直接输入数值）。");

            // 页签4：Detalhes dos recursos（分类按钮在 y=46，面板从 y=86 开始）
            MakeSection("reslist", "rl_cur",   "Moedas e materiais", "", 86, 404);   // 22 项（含Ouro）→ 11 行
            MakeSection("reslist", "rl_gift",  "Presentes",       "", 86, 114);   // 4 项 → 2 行
            MakeSection("reslist", "rl_seed",  "Sementes",       "", 86, 208);   // 10 项 → 5 行
            MakeSection("reslist", "rl_plant", "Plantas",       "", 86, 334);   // 17 项 → 9 行
            MakeSection("reslist", "rl_ore",   "Minérios",       "", 86, 208);   // 9 项 → 5 行
            MakeSection("reslist", "rl_fish",  "Peixes",         "", 86, 492);   // 27 项 → 14 行
            MakeSection("reslist", "rl_boss",  "Itens de chefes",   "", 86, 176);   // 8 项 → 4 行

            var counters = new Dictionary<string, int>();
            foreach (var item in Program.Items)
            {
                SectionPanel target;
                if (!_sectionByGroup.TryGetValue(item.Group, out target)) continue;
                int idx;
                counters.TryGetValue(item.Group, out idx);
                counters[item.Group] = idx + 1;
                int col = idx % 2;
                int row = idx / 2;
                AddRow(target, item, col == 0 ? ColRelX1 : ColRelX2, RowRelTop + row * target.RowHeight);
            }
            // Detalhes dos recursos各分类的计数文案
            RefreshResCategoryCounts();
        }

        private void RefreshResCategoryCounts()
        {
            string suffix = _hasLiveResSnapshot
                ? " · 已同步游戏背包，直接改数字即生效（含 0 清零）"
                : " · 从本启动器启动游戏后自动读取背包，改数字直接设值";
            foreach (var c in ResCats)
            {
                SectionPanel sp;
                if (_sectionByGroup.TryGetValue(c[0], out sp))
                {
                    sp.Count = sp.Rows.Count + " 项" + suffix;
                    sp.Invalidate();
                }
            }
        }

        private void AddRow(SectionPanel parent, ModItem item, int x, int y)
        {
            var row = new RowInfo();
            row.Item = item;
            if (item.LiveResource)
            {
                // Detalhes dos recursos：去掉左侧多余开关，文字直接靠左（前留小菱形标记），右侧实时数值框可随时输入
                row.LabelRect = new Rectangle(x + 18, y + 2, 276, 24);
                parent.Rows.Add(row);

                // 保留隐藏的内部 Check 作为「用户是否主动修改过此资源”标志，保持现有配置/方案/推送逻辑兼容
                var sw = new ToggleSwitch();
                sw.Visible = false;
                sw.Checked = false;
                sw.CheckedChanged += (s, e) => parent.Invalidate(new Rectangle(x, y, 296, 26));
                item.Check = sw;

                var vf = new ValueField();
                vf.SetBounds(x + NumBoxOffset, y, NumBoxW, 24);
                vf.BackColor = C.PlateTop;
                parent.Controls.Add(vf);
                IValueField iv = (IValueField)vf;
                iv.ValueText = item.Default;
                item.Value = iv;
                iv.SetActive(true);

                iv.ValueChanged += (s, e) =>
                {
                    if (_pushing || _syncingResources || !_uiReady) return;
                    string txt = iv.ValueText.Trim();
                    long v;
                    if (!long.TryParse(txt, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) || v < 0) return;
                    string snap;
                    if (_resSnapshotValues.TryGetValue(item.Key, out snap) && snap == v.ToString(CultureInfo.InvariantCulture))
                    {
                        if (sw.Checked) sw.Checked = false;
                    }
                    else
                    {
                        if (!sw.Checked) sw.Checked = true;
                        var multItem = Program.Items.Find(mi => mi.Key == "resourceX3");
                        double multVal = 1;
                        if (multItem != null && multItem.Value != null) double.TryParse(multItem.Value.ValueText, NumberStyles.Float, CultureInfo.InvariantCulture, out multVal);
                        if (multVal != 1 && (DateTime.UtcNow - _lastResMulHint).TotalSeconds > 30)
                        {
                            _lastResMulHint = DateTime.UtcNow;
                            Log("提示：Detalhes dos recursos精确设值不吃「资源获取倍率”；后续拾取该资源仍会按当前倍率放大。");
                        }
                    }
                };
                return;
            }

            row.LabelRect = new Rectangle(x + 48, y + 2, item.Numeric ? NumLabelW : 356, 24);
            parent.Rows.Add(row);

            var toggle = new ToggleSwitch();
            toggle.SetBounds(x, y + 4, 38, 20);
            toggle.BackColor = C.PlateTop;
            toggle.Checked = item.OnByDefault;
            toggle.CheckedChanged += (s, e) => parent.Invalidate(row.LabelRect);
            parent.Controls.Add(toggle);
            item.Check = toggle;

            if (item.Numeric)
            {
                Control field;
                if (item.Choice)
                {
                    var cf = new ChoiceField();
                    cf.Options = item.Choices;
                    field = cf;
                }
                else
                {
                    field = new ValueField();
                }
                field.SetBounds(x + NumBoxOffset, y, NumBoxW, 24);
                field.BackColor = C.PlateTop;
                parent.Controls.Add(field);
                IValueField iv = (IValueField)field;
                iv.ValueText = item.Default;
                item.Value = iv;

                iv.SetActive(toggle.Checked);
                toggle.CheckedChanged += (s, e) => iv.SetActive(toggle.Checked);
            }
        }

        // ===== 心愿祝福：内置「查看祝福编号表”弹窗，可直接按神明浏览 / Pesquisar / 双击一键填入 =====
        private void BuildWishControls()
        {
            _wishEntries = new List<WishEntry>();
            _wishNameByIndex = new Dictionary<int, string>();
            LoadWishlist();
            SectionPanel wishPanel;
            if (!_sectionByGroup.TryGetValue("wish", out wishPanel)) return;

            // 面板空出来的第 6 格（右列第 3 行，与左侧Bênção desejada 5 并排）：放醒目的「Ver lista de bênçãos (1–131)”按钮
            var bList = MakePanelStone(wishPanel, "Ver lista de bênçãos (1–131)", ColRelX2, RowRelTop + 2 * RowH, 404, 24, false);
            bList.TabActive = true;
            bList.Font = Ui.Sans(9F, true);
            bList.Click += (s, e) => ShowWishlistDialog();

            _wishSummary = new PlateLabel();
            _wishSummary.Font = Ui.Sans(9F);
            _wishSummary.ForeColor = C.GoldBright;
            _wishSummary.SetBounds(22, 140, PanelW - 44, 24);
            wishPanel.Controls.Add(_wishSummary);

            RefreshWishSummary();
            for (int i = 1; i <= MaxWishSlots; i++)
            {
                var it = Program.Items.Find(x => x.Key == "wishTrait" + i);
                if (it == null) continue;
                it.Check.CheckedChanged += (s, e) => RefreshWishSummary();
                if (it.Numeric) it.Value.ValueChanged += (s, e) => RefreshWishSummary();
            }
        }

        private void ShowWishlistDialog()
        {
            var dlg = new Form();
            dlg.Text = "Lista de bênçãos desejadas (1–131)";
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.None;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.ShowInTaskbar = false;
            dlg.ClientSize = new Size(980, 660);
            dlg.BackColor = C.BgTop;
            dlg.ForeColor = C.Parchment;
            dlg.Font = Ui.Sans(9.5F);
            dlg.Paint += (s, e) =>
            {
                using (var pen = new Pen(C.GoldDim, 1.2f))
                    e.Graphics.DrawRectangle(pen, 0, 0, dlg.Width - 1, dlg.Height - 1);
            };

            var bar = new TitleBar();
            bar.ShowMinimize = false;
            bar.SetBounds(1, 1, dlg.Width - 2, 34);
            dlg.Controls.Add(bar);

            var tip = new Label();
            tip.Text = "双击任意一行（或选中后点「Preencher espaço vazio”）可直接填入Bênção desejada 1~5；支持按神明筛选或按名称/效果Pesquisar。";
            tip.SetBounds(18, 44, dlg.Width - 36, 20);
            tip.Font = Ui.Sans(9F);
            tip.ForeColor = C.Muted;
            tip.BackColor = Color.Transparent;
            dlg.Controls.Add(tip);

            // 按神明筛选按钮条（Todos + 10 神，980 宽一行全排下）
            var gods = new List<string> { "Todos" };
            foreach (var we in _wishEntries)
                if (!string.IsNullOrEmpty(we.God) && !gods.Contains(we.God)) gods.Add(we.God);

            string curGod = "Todos";
            var godBtns = new List<StoneButton>();
            int gx = 18, gy = 70;

            var searchLbl = new Label();
            searchLbl.Text = "Pesquisar";
            searchLbl.SetBounds(18, 104, 38, 26);
            searchLbl.ForeColor = C.Muted;
            searchLbl.BackColor = Color.Transparent;
            searchLbl.TextAlign = ContentAlignment.MiddleLeft;
            dlg.Controls.Add(searchLbl);

            var searchWrap = new ValueField();
            searchWrap.SetBounds(58, 104, 280, 26);
            searchWrap.BackColor = C.BgTop;
            searchWrap.Inner.TextAlign = HorizontalAlignment.Left;
            dlg.Controls.Add(searchWrap);
            var searchBox = searchWrap.Inner;

            var countLbl = new Label();
            countLbl.SetBounds(350, 104, dlg.Width - 368, 26);
            countLbl.ForeColor = C.GoldBright;
            countLbl.BackColor = Color.Transparent;
            countLbl.TextAlign = ContentAlignment.MiddleRight;
            dlg.Controls.Add(countLbl);

            // 自绘列表 + 深色细滚动条
            var list = new WishListView();
            list.SetBounds(18, 138, dlg.Width - 36, 408);
            dlg.Controls.Add(list);

            // 选中项完整效果预览条（防止长描述在列表单行里被省略号截断）
            var detailBox = new Label();
            detailBox.SetBounds(18, 554, dlg.Width - 36, 44);
            detailBox.BackColor = Color.FromArgb(20, 25, 40);
            detailBox.ForeColor = C.Parchment;
            detailBox.Font = Ui.Sans(9.2F);
            detailBox.Padding = new Padding(10, 4, 10, 4);
            detailBox.TextAlign = ContentAlignment.MiddleLeft;
            detailBox.Paint += (s, e) =>
            {
                using (var pen = new Pen(C.FieldBorder, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, detailBox.Width - 1, detailBox.Height - 1);
            };
            dlg.Controls.Add(detailBox);

            Action updateDetail = () =>
            {
                var we = list.SelectedEntry;
                if (we == null) detailBox.Text = "Nenhuma bênção selecionada";
                else detailBox.Text = we.Index + " · " + we.God + " · " + we.Name + "： " + (we.Effect ?? "");
            };

            Action refill = () =>
            {
                string kw = (searchBox.Text ?? "").Trim();
                var res = new List<WishEntry>();
                foreach (var we in _wishEntries)
                {
                    if (curGod != "Todos" && we.God != curGod) continue;
                    if (kw.Length > 0 &&
                        we.Name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0 &&
                        we.God.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0 &&
                        (we.Effect ?? "").IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0 &&
                        we.Index.ToString(CultureInfo.InvariantCulture) != kw)
                        continue;
                    res.Add(we);
                }
                list.SetItems(res);
                countLbl.Text = "共 " + res.Count + " 个祝福（滚轮浏览 · 双击Preencher espaço vazio）";
                updateDetail();
            };

            Action fillSelected = () =>
            {
                var we = list.SelectedEntry;
                if (we == null) return;
                string idxStr = we.Index.ToString(CultureInfo.InvariantCulture);
                // 优先找值为 0 或空的槽位；全满则覆盖第 5 槽
                ModItem target = null;
                for (int i = 1; i <= MaxWishSlots; i++)
                {
                    var it = Program.Items.Find(x => x.Key == "wishTrait" + i);
                    if (it == null) continue;
                    if (it.Value.ValueText.Trim() == idxStr) { countLbl.Text = "编号 " + idxStr + "「" + we.Name + "”已在心愿槽中"; return; }
                    int cur;
                    if (target == null && (!int.TryParse(it.Value.ValueText.Trim(), out cur) || cur <= 0)) target = it;
                }
                if (target == null) target = Program.Items.Find(x => x.Key == "wishTrait" + MaxWishSlots);
                if (target != null)
                {
                    target.Check.Checked = true;
                    target.Value.ValueText = idxStr;
                    countLbl.Text = "已填入「" + target.Label + "”：" + idxStr + " " + we.Name + "（" + we.God + "）";
                }
            };

            list.SelectionChanged += (s, e) => updateDetail();
            list.ItemActivated += (s, e) => fillSelected();
            searchBox.TextChanged += (s, e) => refill();

            for (int i = 0; i < gods.Count; i++)
            {
                string gName = gods[i];
                int bw = gName.Length >= 5 ? 96 : (gName.Length == 4 ? 86 : (gName.Length == 3 ? 72 : 58));
                if (gx + bw > dlg.Width - 18) { gx = 18; gy += 30; }
                var gb = new StoneButton();
                gb.Text = gName;
                gb.Font = Ui.Sans(8.6F);
                gb.TabActive = (gName == curGod);
                gb.SetBounds(gx, gy, bw, 25);
                gb.Click += (s, e) =>
                {
                    curGod = gName;
                    foreach (var x in godBtns) { x.TabActive = (x.Text == curGod); x.Invalidate(); }
                    refill();
                };
                dlg.Controls.Add(gb);
                godBtns.Add(gb);
                gx += bw + 5;
            }

            var bPick = new StoneButton();
            bPick.Text = "Preencher espaço vazio";
            bPick.TabActive = true;
            bPick.Font = Ui.Sans(9.5F, true);
            bPick.SetBounds(dlg.Width - 274, 610, 120, 34);
            bPick.Click += (s, e) => fillSelected();
            dlg.Controls.Add(bPick);

            var bClose = new StoneButton();
            bClose.Text = "Fechar";
            bClose.Primary = true;
            bClose.Font = Ui.Sans(9.5F, true);
            bClose.SetBounds(dlg.Width - 142, 610, 124, 34);
            bClose.Click += (s, e) => dlg.Close();
            dlg.Controls.Add(bClose);
            dlg.CancelButton = bClose;

            refill();
            dlg.ShowDialog(this);
        }

        private void LoadWishlist()
        {
            try
            {
                string path = Path.Combine(Program.ExeDir, @"data\wishlist.txt");
                if (!File.Exists(path)) return;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    string[] parts = line.Split('|');
                    if (parts.Length < 4) continue;
                    int idx;
                    if (!int.TryParse(parts[0].Trim(), out idx) || idx <= 0) continue;
                    var e = new WishEntry();
                    e.Index = idx;
                    e.Trait = parts[1].Trim();
                    e.Name = parts[2].Trim();
                    e.God = parts[3].Trim();
                    e.Effect = parts.Length >= 5 ? parts[4].Trim() : "";
                    _wishEntries.Add(e);
                    if (!_wishNameByIndex.ContainsKey(idx))
                        _wishNameByIndex[idx] = e.Name + "（" + e.God + "）";
                }
            }
            catch
            {
                // 缺文件/损坏：保留空表，界面仍可用（只显示编号）
            }
        }

        private void ReloadWishlist()
        {
            _wishEntries = new List<WishEntry>();
            _wishNameByIndex = new Dictionary<int, string>();
            LoadWishlist();
            RefreshWishSummary();
        }

        private void RefreshWishSummary()
        {
            if (_wishSummary == null || _wishNameByIndex == null) return;
            if (_wishNameByIndex.Count == 0)
            {
                _wishSummary.Text = "未找到祝福数据文件，请确认 data\\wishlist.txt 存在（编号 1~131 仍可手动填写）。";
                _wishSummary.Invalidate();
                return;
            }
            var parts = new List<string>();
            for (int i = 1; i <= MaxWishSlots; i++)
            {
                var it = Program.Items.Find(x => x.Key == "wishTrait" + i);
                if (it == null || !it.Numeric || !it.Check.Checked) continue;
                int idx;
                if (!int.TryParse(it.Value.ValueText.Trim(), out idx)) continue;
                if (idx <= 0) continue;
                string nm;
                string txt = _wishNameByIndex.TryGetValue(idx, out nm)
                    ? idx + " " + nm
                    : "编号" + idx + "（无效）";
                if (!parts.Contains(txt)) parts.Add(txt);
            }
            if (parts.Count == 0)
                _wishSummary.Text = "当前未指定心愿：点「查看祝福编号表”双击直接填入，或手动输入 1~131（0 = Não especificar）。";
            else
                _wishSummary.Text = "已选心愿（" + parts.Count + "/" + MaxWishSlots + "）：" + string.Join("；", parts.ToArray());
            _wishSummary.Invalidate();
        }

        // ===== v1.6 方案库：手动保存/加载/删除，最多 5 个（存在 schemes\ 文件夹；不自动记忆、不改 launcher.cfg） =====
        private string SchemeDir
        {
            get { return Path.Combine(Program.ExeDir, "schemes"); }
        }

        private void BuildSchemePanel()
        {
            var panel = new SectionPanel();
            panel.Title = "Planos (salvar/carregar manualmente)";
            panel.Count = "已存 0/" + SchemeMax + " · 加载只改当前界面，不自动保存";
            panel.SetBounds(PanelX, 650, PanelW, 88);
            Controls.Add(panel);
            _schemePanel = panel;

            var lbl = new PlateLabel();
            lbl.Text = "Nome do plano";
            lbl.Font = Ui.Sans(9F);
            lbl.ForeColor = C.Muted;
            lbl.SetBounds(22, 43, 52, 26);
            panel.Controls.Add(lbl);

            // 自绘暗槽包装Nome do plano输入框，避免 WinForms FixedSingle 原生黑/白边违和
            var nameWrap = new ValueField();
            nameWrap.SetBounds(76, 43, 188, 26);
            nameWrap.Inner.TextAlign = HorizontalAlignment.Left;
            nameWrap.Inner.MaxLength = 16;
            panel.Controls.Add(nameWrap);
            _schemeName = nameWrap.Inner;

            // 自绘选择框（替代原生 ComboBox）
            _schemeList = new SchemeListField();
            _schemeList.SetBounds(274, 43, 256, 26);
            _schemeList.SelectedChanged += (s, e) =>
            {
                string sel = _schemeList.SelectedItem;
                if (!string.IsNullOrEmpty(sel) && _schemeName != null) _schemeName.Text = sel;
            };
            panel.Controls.Add(_schemeList);

                // 左侧导航：Salvar plano用幽绿次主色（炽焰橙 Primary 只留给左下角「Aplicar e iniciar o jogo”唯一主角）
            var bSave = MakePanelStone(panel, "Salvar plano", 544, 42, 100, 28, false);
            bSave.TabActive = true;
            bSave.Click += (s, e) => DoSaveScheme();

            var bLoad = MakePanelStone(panel, "Carregar plano", 652, 42, 100, 28, false);
            bLoad.Click += (s, e) => DoLoadScheme();

            var bDel = MakePanelStone(panel, "Excluir plano", 760, 42, 100, 28, false);
            bDel.Danger = true;
            bDel.Click += (s, e) => DoDeleteScheme();

            RefreshSchemeList(null);
        }

        private StoneButton MakePanelStone(SectionPanel panel, string text, int x, int y, int w, int h, bool primary)
        {
            var b = new StoneButton();
            b.Text = text;
            b.Primary = primary;
            b.InPanel = true;
            b.SetBounds(x, y, w, h);
            panel.Controls.Add(b);
            return b;
        }

        private static string SanitizeSchemeName(string raw)
        {
            string s = (raw ?? "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            s = s.Trim().Trim('.');
            if (s.Length > 16) s = s.Substring(0, 16);
            return s;
        }

        private List<string> ListSchemes()
        {
            var names = new List<string>();
            try
            {
                if (Directory.Exists(SchemeDir))
                {
                    var files = Directory.GetFiles(SchemeDir, "*.cfg");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    foreach (var f in files) names.Add(Path.GetFileNameWithoutExtension(f));
                }
            }
            catch { }
            return names;
        }

        private void RefreshSchemeList(string select)
        {
            if (_schemeList == null) return;
            var names = ListSchemes();
            _schemeList.SetItems(names, select);
            if (_schemePanel != null)
            {
                _schemePanel.Count = "已存 " + names.Count + "/" + SchemeMax + " · 加载只改当前界面，不自动保存";
                _schemePanel.Invalidate();
            }
        }

        // 核心读写（不弹窗，供 UI 与自测共用）
        private bool SaveSchemeCore(string rawName, out string savedName, out string error)
        {
            savedName = null;
            error = null;
            string name = SanitizeSchemeName(rawName);
            if (name.Length == 0) { error = "Digite um nome para o plano (1–16 caracteres válidos)."; return false; }
            string path = Path.Combine(SchemeDir, name + ".cfg");
            if (!File.Exists(path) && ListSchemes().Count >= SchemeMax)
            {
                error = "方案库已满（最多 " + SchemeMax + " 个）。请先选中一个旧方案点「Excluir plano”，再保存新方案。";
                return false;
            }
            try
            {
                if (!Directory.Exists(SchemeDir)) Directory.CreateDirectory(SchemeDir);
                File.WriteAllText(path, BuildStateFileText(), Encoding.UTF8);
                savedName = name;
                return true;
            }
            catch (Exception ex)
            {
                error = "Falha ao salvar o plano:" + ex.Message;
                return false;
            }
        }

        private int LoadSchemeCore(string name, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(name)) { error = "Selecione primeiro um plano salvo na lista."; return -1; }
            string path = Path.Combine(SchemeDir, name + ".cfg");
            if (!File.Exists(path)) { error = "Arquivo do plano não encontrado:" + name + ".cfg"; return -1; }
            try
            {
                int applied = 0;
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string rest = line.Substring(eq + 1).Trim();
                    var it = Program.Items.Find(x => x.Key == key);
                    if (it == null) continue;
                    int colon = rest.IndexOf(':');
                    string flag = colon >= 0 ? rest.Substring(0, colon).Trim() : rest;
                    string val = colon >= 0 ? rest.Substring(colon + 1).Trim() : null;
                    SetItem(key, flag == "1", it.Numeric ? val : null);
                    applied++;
                }
                ValidateNumbers(false);
                return applied;
            }
            catch (Exception ex)
            {
                error = "Falha ao carregar o plano:" + ex.Message;
                return -1;
            }
        }

        private bool DeleteSchemeCore(string name, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(name)) { error = "Selecione primeiro um plano salvo na lista."; return false; }
            string path = Path.Combine(SchemeDir, name + ".cfg");
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return true;
            }
            catch (Exception ex)
            {
                error = "Falha ao excluir o plano:" + ex.Message;
                return false;
            }
        }

        private void DoSaveScheme()
        {
            string pre = SanitizeSchemeName(_schemeName.Text);
            bool existed = pre.Length > 0 && File.Exists(Path.Combine(SchemeDir, pre + ".cfg"));
            string saved, err;
            if (!SaveSchemeCore(_schemeName.Text, out saved, out err))
            {
                MessageBox.Show(this, err, Program.AppName);
                return;
            }
            _schemeName.Text = saved;
            RefreshSchemeList(saved);
            Log((existed ? "Plano substituído: “" : "Plano salvo: “") + saved + "”（" + Program.Items.Count + " 项）。下次打开启动器在方案列表选中它点「Carregar plano”即可。");
        }

        private void DoLoadScheme()
        {
            string name = _schemeList == null ? null : (_schemeList.SelectedItem as string);
            string err;
            int n = LoadSchemeCore(name, out err);
            if (n < 0)
            {
                MessageBox.Show(this, err, Program.AppName);
                return;
            }
            if (!string.IsNullOrEmpty(name) && _schemeName != null) _schemeName.Text = name;
            Log("Plano carregado: “" + name + "”：" + n + " 项已回填到界面（游戏运行中会自动实时推送；未运行时点「应用勾选并启动游戏”生效）。");
        }

        private void DoDeleteScheme()
        {
            string name = _schemeList == null ? null : (_schemeList.SelectedItem as string);
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show(this, "Selecione primeiro um plano salvo na lista.", Program.AppName);
                return;
            }
            if (MessageBox.Show(this, "Tem certeza de que deseja excluir o plano “" + name + "”? (Esta ação não pode ser desfeita.)", Program.AppName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string err;
            if (!DeleteSchemeCore(name, out err))
            {
                MessageBox.Show(this, err, Program.AppName);
                return;
            }
            RefreshSchemeList(null);
            Log("Plano excluído: “" + name + "”。");
        }

        private void BuildButtons()
        {
            int sx = 16, sw = SideW - 32; // 侧栏按钮统一宽 212

            // 侧栏「Predefinições rápidas”区（y=412 起，竖排 3 枚）
            var bPresetCausal = MakeStone("Predefinição leve · recursos sem alterar combate", sx, 412, sw, 36, false);
            bPresetCausal.Font = Ui.Sans(9.2F);
            bPresetCausal.Click += (s, e) => ApplyPreset("causal");

            var bPresetFun = MakeStone("Predefinição divertida · poder máximo", sx, 456, sw, 36, false);
            bPresetFun.Font = Ui.Sans(9.2F);
            bPresetFun.Click += (s, e) => ApplyPreset("fun");

            var bPresetInit = MakeStone("Padrão inicial · restaurar", sx, 500, sw, 36, false);
            bPresetInit.Font = Ui.Sans(9.2F);
            bPresetInit.Click += (s, e) => { ApplyPreset("initial"); SwitchTab("combat"); };

            // 侧栏「Ações rápidas”区（y=580 起：当前页全选/全不选 + 恢复原版）
            var bAll = MakeStone("Selecionar tudo nesta página", sx, 580, (sw - 8) / 2, 32, false);
            bAll.Font = Ui.Sans(9F);
            bAll.Click += (s, e) => SetCurrentViewChecked(true);

            var bNone = MakeStone("Desmarcar tudo nesta página", sx + (sw - 8) / 2 + 8, 580, (sw - 8) / 2, 32, false);
            bNone.Font = Ui.Sans(9F);
            bNone.Click += (s, e) => SetCurrentViewChecked(false);

            var bPath = MakeStone("Escolher pasta do jogo", sx, 668, sw, 34, false);
            bPath.Click += (s, e) =>
            {
                if (Program.IsGameRunning())
                {
                    MessageBox.Show(this, "O jogo está em execução. Feche-o primeiro.", Program.AppName);
                    return;
                }
                if (!Program.ChooseGameExe(this)) return;
                Log("Jogo selecionado: " + Program.GameExe);
                RefreshMode();
            };

            var bVanilla = MakeStone("Restaurar arquivos originais", sx, 622, sw, 34, false);
            bVanilla.Danger = true;
            bVanilla.Click += (s, e) => DoRestore();

            // 侧栏最底部主行动按钮（唯一锻金大 CTA）
            var bApply = MakeStone("Aplicar e iniciar o jogo", sx, 738, sw, 48, true);
            bApply.Font = Ui.Serif(12.5F, true);
            bApply.Click += (s, e) => DoApply();

            // 保留 _status 字段供 Log() 写入，实际显示统一交给底部 LogStrip，避免重复两行文字
            _status.Visible = false;
            Controls.Add(_status);
        }

        private void SetCurrentViewChecked(bool check)
        {
            foreach (var it in Program.Items)
            {
                if (it.Tab != _activeTab) continue;
                if (it.LiveResource) continue;   // Detalhes dos recursos页无开关，不参与Selecionar tudo nesta página/全不选
                if (_activeTab == "reslist" && it.Group != _resCat) continue;
                it.Check.Checked = check;
            }
        }

        private StoneButton MakeStone(string text, int x, int y, int w, int h, bool primary)
        {
            var b = new StoneButton();
            b.Text = text;
            b.Primary = primary;
            b.SetBounds(x, y, w, h);
            Controls.Add(b);
            return b;
        }

        private void BuildLogArea()
        {
            // 右侧底部单行日志条（贴齐方案库下方，无滚动条，只显示最新一条状态）
            _logStrip.SetBounds(PanelX, 748, PanelW, 38);
            Controls.Add(_logStrip);
        }

        private bool IsLiveMode()
        {
            return Program.IsGameRunning() && Program.IsModdedInstalled();
        }

        private int _lastWishGod = 1;

        private void UpdateGodPanelHint()
        {
            if (_godPanel == null || Program.Items == null) return;
            var wish = Program.Items.Find(x => x.Key == "wishGod");
            int wishIdx = 0;
            if (wish != null && wish.Check != null && wish.Check.Checked && wish.Value != null)
                int.TryParse(wish.Value.ValueText, out wishIdx);
            if (wishIdx <= 0 || wish == null || wish.Choices == null || wishIdx >= wish.Choices.Length)
            {
                _godPanel.HeaderHint = "";
                _godPanel.HeaderHintWarn = false;
                _godPanel.DimBanRows = false;
                _godPanel.Invalidate();
                _lastGodConflictLog = "";
                return;
            }
            string godName = wish.Choices[wishIdx];
            var banItem = Program.Items.Find(x => x.Key.StartsWith("ban", StringComparison.Ordinal) && x.Label == "Bloquear ·" + godName);
            bool conflict = banItem != null && banItem.Check != null && banItem.Check.Checked;
            _godPanel.DimBanRows = !conflict;
            _godPanel.HeaderHintWarn = conflict;
            _godPanel.HeaderHint = conflict ? "Conflito: o deus desejado também está bloqueado. O bloqueio tem prioridade!" : "Desejo ativo: os demais bloqueios não afetam o deus escolhido";
            _godPanel.Invalidate();
            if (conflict)
            {
                if (_lastGodConflictLog != godName)
                {
                    _lastGodConflictLog = godName;
                    Log("提醒：当前祈愿的「" + godName + "”已被勾选屏蔽，按规则屏蔽优先生效。");
                }
            }
            else
            {
                _lastGodConflictLog = "";
            }
        }

        private void OnAnyChange()
        {
            UpdateGodPanelHint();
            if (!_uiReady || _pushing || _syncingResources) return;
            if (IsLiveMode())
            {
                _liveTimer.Stop();
                _liveTimer.Start();
            }
        }

        // 解析游戏 stdout 传回的资源快照：[MODRES] Money=250;MetaCurrency=1200;...
        // 回填到「Detalhes dos recursos”各输入框，跳过玩家当前正聚焦打字的那个框
        private void HandleGameOutputLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            int idx = line.IndexOf("[MODRES] ", StringComparison.Ordinal);
            if (idx < 0) return;
            string payload = line.Substring(idx + 9).Trim();
            if (payload.Length == 0) return;
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string>(ApplyResourceSnapshot), payload); }
                catch { }
            }
            else
            {
                ApplyResourceSnapshot(payload);
            }
        }

        private void ApplyResourceSnapshot(string payload)
        {
            if (IsDisposed || string.IsNullOrEmpty(payload)) return;
            var map = new Dictionary<string, string>();
            foreach (var seg in payload.Split(';'))
            {
                int eq = seg.IndexOf('=');
                if (eq <= 0 || eq >= seg.Length - 1) continue;
                string name = seg.Substring(0, eq).Trim();
                string val = seg.Substring(eq + 1).Trim();
                if (name.Length > 0 && val.Length > 0) map["resSet_" + name] = val;
            }
            if (map.Count == 0) return;

            bool firstSync = !_hasLiveResSnapshot;
            _hasLiveResSnapshot = true;
            _syncingResources = true;
            try
            {
                foreach (var it in Program.Items)
                {
                    if (!it.LiveResource) continue;
                    string liveVal;
                    if (!map.TryGetValue(it.Key, out liveVal)) continue;
                    _resSnapshotValues[it.Key] = liveVal;

                    var vf = it.Value as ValueField;
                    bool editing = vf != null && vf.Inner != null && vf.Inner.Focused;
                    if (editing) continue;

                    if (it.Value.ValueText != liveVal)
                        it.Value.ValueText = liveVal;
                    if (it.Check != null && it.Check.Checked)
                        it.Check.Checked = false;
                }
            }
            finally
            {
                _syncingResources = false;
            }
            if (firstSync) RefreshResCategoryCounts();
        }

        private void Log(string s)
        {
            _logStrip.Line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            _status.Text = s;
        }

        private void RefreshMode()
        {
            bool modded = Program.IsModdedInstalled();
            bool running = Program.IsGameRunning();
            if (running && modded)
            {
                // 已连接：青色呼吸点 + 明确文案
                _chipRun.Text = "Conectado · efeito em tempo real";
                _chipRun.Dot = C.Accent;
                _chipRun.Pulse = true;
            }
            else if (running)
            {
                _chipRun.Text = "Jogo em execução (scripts originais)";
                _chipRun.Dot = Color.FromArgb(226, 176, 96);
                _chipRun.Pulse = false;
            }
            else
            {
                _chipRun.Text = "Jogo não está em execução";
                _chipRun.Dot = Color.FromArgb(112, 128, 122);
                _chipRun.Pulse = false;
                if (_hasLiveResSnapshot && _gameProc != null && _gameProc.HasExited)
                {
                    _hasLiveResSnapshot = false;
                    _resSnapshotValues.Clear();
                    RefreshResCategoryCounts();
                }
            }
        }

        // 规则：每次启动都回到初始数值（数值类的初始值 = 原版效果），不读取上次保存的配置，
        // 也不从已安装脚本的配置段回填；要变动由用户自己当场改。
        private void ResetToDefaults()
        {
            _syncingResources = true;
            try
            {
                foreach (var it in Program.Items)
                {
                    if (it.LiveResource)
                    {
                        it.Check.Checked = false;
                        string snap;
                        it.Value.ValueText = _resSnapshotValues.TryGetValue(it.Key, out snap) ? snap : it.Default;
                    }
                    else
                    {
                        it.Check.Checked = it.OnByDefault;
                        if (it.Numeric) it.Value.ValueText = it.Default;
                    }
                }
            }
            finally
            {
                _syncingResources = false;
            }
        }

        // 场景预设：三个预设都基于初始值叠加（“初始预设”= Todos回初始值），不持久化
        private void ApplyPreset(string name)
        {
            ResetToDefaults();
            if (name == "causal")
            {
                // 护肝：减肝但不改战斗数值（伤害/速度/无敌都保持原版）
                SetItem("resourceX3", true, "3");
                SetItem("keepsakeX8", true, "8");
                SetItem("consumable4", true, "4");
                SetItem("rerollBonus", true, "8");
                SetItem("rerollFree", true, null);
                SetItem("hammerReroll", true, null);
                SetItem("freeBuy", true, null);
                SetItem("moneyAdd", true, "3000");
                Log("已套用「护肝预设”：资源×3 / 零元购 / 无限重选+8骰子 / 锤子可刷新 / Ouro+3000；战斗数值保持原版。");
            }
            else if (name == "fun")
            {
                // 爽玩：战斗 + 祝福 + 资源全套拉满
                SetItem("damageX4", true, "5");
                SetItem("resourceX3", true, "5");
                SetItem("moveSpeed", true, "1.5");
                SetItem("attackSpeed", true, "2");
                SetItem("choices20", true, "5");
                SetItem("startHammers", true, "1");
                SetItem("gameSpeed", true, "1.5");
                SetItem("rerollBonus", true, "9");
                SetItem("rerollFree", true, null);
                SetItem("hammerReroll", true, null);
                SetItem("freeBuy", true, null);
                SetItem("moneyAdd", true, "5000");
                SetItem("infMana", true, null);
                SetItem("crit100", true, null);
                Log("已套用「爽玩预设”：伤害×5 / 攻速×2 / 移速×1.5 / 5选项 / 必暴击 / 无限重选 / 零元购 / Ouro+5000 等。");
            }
            else
            {
                Log("已套用「初始预设”：Todos回到初始数值（= 原版效果）。");
            }
            RefreshMode();
            UpdateGodPanelHint();
        }

        private void SetItem(string key, bool on, string value)
        {
            var it = Program.Items.Find(x => x.Key == key);
            if (it == null) return;
            it.Check.Checked = on;
            if (value != null && it.Numeric) it.Value.ValueText = value;
        }

        // 当前界面状态文本（key=1:值 / key=0:值 / key=1 / key=0），launcher.cfg 与方案库文件共用同一格式
        private string BuildStateFileText()
        {
            var sb = new StringBuilder();
            foreach (var it in Program.Items)
            {
                sb.Append(it.Key + "=" + (it.Check.Checked ? "1" : "0"));
                if (it.Numeric) sb.Append(":" + it.Value.ValueText.Trim());
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private void SaveConfig()
        {
            File.WriteAllText(Program.CfgPath, BuildStateFileText(), Encoding.UTF8);
        }

        private void DoRestore()
        {
            Program.InvalidateModdedCache();
            if (Program.IsGameRunning())
            {
                MessageBox.Show(this, "O jogo está em execução. Feche-o primeiro.", Program.AppName);
                return;
            }
            try
            {
                try { Program.EnsureVanillaBackup(); } catch { }
                int total = Directory.Exists(Program.ModdedDir) ? Directory.GetFiles(Program.ModdedDir, "*.lua").Length : 0;
                if (!Directory.Exists(Program.VanillaDir) || Directory.GetFiles(Program.VanillaDir, "*.lua").Length == 0)
                {
                    MessageBox.Show(this, "本机尚未生成原版备份（首次点「Aplicar e iniciar o jogo”时会自动备份你的原脚本）。\r\n请在 Steam 右键 Hades II → 属性 → 已安装文件 → 验证游戏文件完整性，即可恢复纯净原版。", Program.AppName);
                    Log("未找到本机原版备份，请用 Steam 验证游戏文件完整性恢复。");
                    return;
                }
                int n = 0;
                foreach (var f in Directory.GetFiles(Program.VanillaDir, "*.lua"))
                {
                    File.Copy(f, Path.Combine(Program.ScriptsDir, Path.GetFileName(f)), true);
                    n++;
                }
                try
                {
                    foreach (string live in Program.LiveConfigPaths())
                        if (File.Exists(live)) File.Delete(live);
                }
                catch { }
                Log("已Restaurar arquivos originais " + n + " 个。游戏文件回到未改动状态。");
                if (total > 0 && n < total)
                    MessageBox.Show(this, "已恢复 " + n + "/" + total + " 个脚本；部分脚本无本机备份，请在 Steam 中「验证游戏文件完整性”补齐。", Program.AppName);
                RefreshMode();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Falha ao restaurar:" + ex.Message, Program.AppName);
            }
        }

        // 校验所有启用的数值项；返回 false 表示有非法输入（showErrors=false 时静默）
        private bool ValidateNumbers(bool showErrors)
        {
            var bad = new List<string>();
            foreach (var it in Program.Items)
            {
                if (!it.Numeric || !it.Check.Checked) continue;
                double v;
                bool ok = double.TryParse(it.Value.ValueText.Trim().Replace('，', '.').Replace(',', '.'),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out v);
                if (ok)
                {
                    if (it.Integer) v = Math.Round(v);
                    if (v < it.Min) v = it.Min;
                    if (v > it.Max) v = it.Max;
                    it.Value.ValueText = it.Integer ? ((long)v).ToString(CultureInfo.InvariantCulture) : Program.FormatNumber(v);
                }
                else
                {
                    bad.Add(it.Label);
                }
            }
            if (bad.Count > 0)
            {
                if (showErrors)
                {
                    MessageBox.Show(this, "以下数值不是有效数字，请修改后再启动：\n\n" + string.Join("\n", bad),
                        Program.AppName);
                }
                return false;
            }
            return true;
        }

        private string BuildConfigBlock()
        {
            var sb = new StringBuilder();
            sb.AppendLine(Program.MarkBegin);
            sb.AppendLine("-- Generated by launcher; do not edit manually.");
            sb.AppendLine("MODConfig =");
            sb.AppendLine("{");
            foreach (var it in Program.Items)
            {
                if (it.Numeric)
                {
                    if (it.Check.Checked)
                    {
                        double v = double.Parse(it.Value.ValueText.Trim(), CultureInfo.InvariantCulture);
                        sb.AppendLine("\t" + it.Key + " = " + Program.FormatNumber(v) + ",");
                    }
                    else
                    {
                        sb.AppendLine("\t" + it.Key + " = false,");
                    }
                }
                else
                {
                    sb.AppendLine("\t" + it.Key + " = " + (it.Check.Checked ? "true" : "false") + ",");
                }
            }
            sb.AppendLine("}");
            sb.AppendLine(Program.MarkEnd);
            return sb.ToString();
        }

        // 读取界面上的游戏速度（未勾选按原速 1.0）
        private static double GetSpeedValue()
        {
            ModItem it = Program.Items.Find(x => x.Key == "gameSpeed");
            if (it == null || !it.Check.Checked) return 1.0;
            double v;
            if (!double.TryParse(it.Value.ValueText.Trim().Replace(',', '.'),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return 1.0;
            if (v < 0.2) v = 0.2; else if (v > 3) v = 3;
            return v;
        }

        // 当前 UI 状态快照：key -> "1:<数值>" / "0"
        private Dictionary<string, string> CaptureCurrentState()
        {
            var state = new Dictionary<string, string>();
            foreach (var it in Program.Items)
            {
                if (it.Numeric)
                {
                    if (it.Check.Checked)
                        state[it.Key] = "1:" + it.Value.ValueText.Trim().Replace(',', '.');
                    else
                        state[it.Key] = "0";
                }
                else
                {
                    state[it.Key] = it.Check.Checked ? "1" : "0";
                }
            }
            return state;
        }

        // 根据与上次推送的差异生成按键计划
        private List<string[]> BuildPushPlan(Dictionary<string, string> desired)
        {
            var plan = new List<string[]>();
            foreach (var it in Program.Items)
            {
                string want;
                if (!desired.TryGetValue(it.Key, out want)) continue;
                string last;
                if (_lastPushed.TryGetValue(it.Key, out last) && last == want) continue;

                if (it.Numeric)
                {
                    if (want == "0")
                    {
                        plan.Add(new string[] { it.Key, "0" });
                    }
                    else
                    {
                        double v = double.Parse(want.Substring(2), CultureInfo.InvariantCulture);
                        long enc = (long)Math.Round(v * 10);
                        plan.Add(new string[] { it.Key, enc.ToString(CultureInfo.InvariantCulture) });
                    }
                }
                else
                {
                    plan.Add(new string[] { it.Key, null });
                }
            }
            return plan;
        }

        private void UpdatePayloadConfigBlock()
        {
            string srcMain = Path.Combine(Program.ModdedDir, "Main.lua");
            string text = File.ReadAllText(srcMain, Encoding.UTF8);
            int i0 = text.IndexOf(Program.MarkBegin, StringComparison.Ordinal);
            int i1 = text.IndexOf(Program.MarkEnd, StringComparison.Ordinal);
            if (i0 < 0 || i1 < 0 || i1 < i0) return;
            text = text.Substring(0, i0) + BuildConfigBlock() + text.Substring(i1 + Program.MarkEnd.Length);
            File.WriteAllText(srcMain, text, new UTF8Encoding(false));
        }

        // 实时通道：写 MODLive.lua，游戏内 MOD 每约 0.5 秒轮询读取并应用。
        // 不用合成按键是因为本游戏忽略一切注入输入（实测 SendInput 对普通窗口有效、对游戏无效）。
        private void WriteLiveConfig(Dictionary<string, string> desired)
        {
            var sb = new StringBuilder();
            sb.AppendLine("-- 实时配置：由启动器自动生成，请勿手动修改");
            sb.AppendLine("return {");
            foreach (var it in Program.Items)
            {
                string v;
                if (!desired.TryGetValue(it.Key, out v)) continue;
                if (it.Numeric)
                {
                    if (v == "0")
                        sb.AppendLine("\t" + it.Key + " = false,");
                    else
                    {
                        double d = double.Parse(v.Substring(2), CultureInfo.InvariantCulture);
                        sb.AppendLine("\t" + it.Key + " = " + d.ToString("0.###", CultureInfo.InvariantCulture) + ",");
                    }
                }
                else
                {
                    sb.AppendLine("\t" + it.Key + " = " + (v == "1" ? "true" : "false") + ",");
                }
            }
            sb.AppendLine("}");

            foreach (string target in Program.LiveConfigPaths())
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                string tmp = target + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(target))
                {
                    try { File.Replace(tmp, target, null); }
                    catch { File.Copy(tmp, target, true); File.Delete(tmp); }
                }
                else
                {
                    File.Move(tmp, target);
                }
            }
        }

        private void TryLiveApply(bool fromButton)
        {
            if (_pushing) return;
            if (!Program.IsGameRunning())
            {
                if (fromButton) MessageBox.Show(this, "O jogo não está em execução.\n\n请用「应用勾选并启动游戏”启动游戏；游戏运行中再来调整。",
                    Program.AppName);
                return;
            }
            if (!Program.IsModdedInstalled())
            {
                if (fromButton) MessageBox.Show(this, "当前游戏文件是原版，实时配置不会生效。\n\n请先点「应用勾选并启动游戏”。",
                    Program.AppName);
                return;
            }
            if (!ValidateNumbers(false))
            {
                if (fromButton) MessageBox.Show(this, "Há valores inválidos. Corrija-os primeiro.", Program.AppName);
                return;
            }

            // 速度走进程注入，不依赖 MODLive.lua 的轮询
            double spd = GetSpeedValue();
            if (!SpeedHack.ApplyToGame(spd) && spd != 1.0)
                Log("游戏速度注入未成功（可能权限不足或游戏版本变化），速度不生效。");

            var desired = CaptureCurrentState();
            var plan = BuildPushPlan(desired);
            if (plan.Count == 0)
            {
                if (fromButton) Log("Não há alterações para sincronizar.");
                _lastPushed = desired;
                return;
            }

            _pushing = true;
            try
            {
                UpdatePayloadConfigBlock();
                WriteLiveConfig(desired);

                _lastPushed = desired;
                Log("已实时推送 " + plan.Count + " 项设置（约 1 秒内在游戏中生效）。");
                RefreshMode();
            }
            catch (Exception ex)
            {
                if (fromButton) MessageBox.Show(this, "Falha na sincronização em tempo real:" + ex.Message, Program.AppName);
                else Log("Falha na sincronização em tempo real:" + ex.Message);
            }
            finally
            {
                _pushing = false;
            }
        }

        private void DoApply()
        {
            Program.InvalidateModdedCache();
            if (Program.IsGameRunning())
            {
                TryLiveApply(true);
                return;
            }
            if (!ValidateNumbers(true)) return;
            try
            {
                string srcMain = Path.Combine(Program.ModdedDir, "Main.lua");
                string text = File.ReadAllText(srcMain, Encoding.UTF8);
                int i0 = text.IndexOf(Program.MarkBegin, StringComparison.Ordinal);
                int i1 = text.IndexOf(Program.MarkEnd, StringComparison.Ordinal);
                if (i0 < 0 || i1 < 0 || i1 < i0)
                    throw new InvalidOperationException("modded/Main.lua 缺少配置标记段");

                string newBlock = BuildConfigBlock();
                text = text.Substring(0, i0) + newBlock + text.Substring(i1 + Program.MarkEnd.Length);
                File.WriteAllText(srcMain, text, new UTF8Encoding(false));

                Program.EnsureVanillaBackup();
                int n = 0;
                foreach (var f in Directory.GetFiles(Program.ModdedDir, "*.lua"))
                {
                    File.Copy(f, Path.Combine(Program.ScriptsDir, Path.GetFileName(f)), true);
                    n++;
                }
                int on = 0;
                foreach (var it in Program.Items) if (it.Check.Checked) on++;
                WriteLiveConfig(CaptureCurrentState());
                _lastPushed = CaptureCurrentState();
                Log("已应用 " + n + " 个脚本文件，开启 " + on + " 个 MOD。");
                RefreshMode();

                LaunchGame();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Falha ao aplicar:" + ex.Message, Program.AppName);
            }
        }

        private void LaunchGame()
        {
            string exe = Program.GameExe;
            if (!File.Exists(exe))
            {
                MessageBox.Show(this, "Executável do jogo não encontrado:" + exe, Program.AppName);
                return;
            }
            var psi = new ProcessStartInfo(exe);
            psi.WorkingDirectory = Program.GameRoot;
            psi.Arguments = "/c ../ /steampowered /VerboseScriptLogging=false /DebugKeysEnabled=true /UnsafeDebugKeysEnabled=false /LiveCreateTextures=false /CheckNonExistingTextures=false /DirectLoadShell=true /SaveCollectionRateFloat=0.0 /SaveCollectionDeathInterval=10 /strictpackagechecks=true /ProgressionVersion=4 /IncludeInputStateWithBugReport /AllowManualBugReports=false";
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            var gameProc = Process.Start(psi);
            _gameProc = gameProc;
            try
            {
                var dbgWriter = new StreamWriter(Path.Combine(Program.ExeDir, "game_debug.log"), false, new UTF8Encoding(false));
                dbgWriter.AutoFlush = false;
                object dbgGate = new object();
                gameProc.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null) return;
                    if (e.Data.IndexOf("[MODRES] ", StringComparison.Ordinal) >= 0)
                        HandleGameOutputLine(e.Data);
                    else
                        lock (dbgGate) dbgWriter.WriteLine(e.Data);
                };
                gameProc.ErrorDataReceived += (s, e) => { if (e.Data != null) { lock (dbgGate) dbgWriter.WriteLine(e.Data); } };
                gameProc.BeginOutputReadLine();
                gameProc.BeginErrorReadLine();
                System.Threading.Timer flushTimer = null;
                flushTimer = new System.Threading.Timer(_ =>
                {
                    try
                    {
                        if (gameProc.HasExited)
                        {
                            lock (dbgGate) { try { dbgWriter.Flush(); dbgWriter.Dispose(); } catch { } }
                            flushTimer.Dispose();
                            return;
                        }
                        lock (dbgGate) dbgWriter.Flush();
                    }
                    catch { }
                }, null, 3000, 3000);
            }
            catch { }
            Log("游戏已启动（MOD 检测弹窗会自动确认）。");

            var t = new Thread(AutoDismissModal);
            t.IsBackground = true;
            t.Start();
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr h, StringBuilder sb, int max);

        private static IntPtr FindDialogButton(IntPtr dialog)
        {
            IntPtr found = IntPtr.Zero;
            EnumChildWindows(dialog, (h, l) =>
            {
                var sb = new StringBuilder(64);
                GetClassName(h, sb, 64);
                if (sb.ToString() == "Button") { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static IntPtr FindDetectionModal()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h)) return true;
                var sb = new StringBuilder(256);
                GetWindowText(h, sb, 256);
                if (sb.ToString() == "Script modification detected.")
                {
                    found = h;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private void AutoDismissModal()
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < 150)
            {
                IntPtr h = FindDetectionModal();
                if (h != IntPtr.Zero)
                {
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        ShowWindow(h, 9);
                        SetForegroundWindow(h);
                        Thread.Sleep(350);
                        IntPtr btn = FindDialogButton(h);
                        if (btn != IntPtr.Zero)
                            PostMessage(btn, 0x00F5, IntPtr.Zero, IntPtr.Zero);
                        PostMessage(h, 0x0100, (IntPtr)0x0D, IntPtr.Zero);
                        PostMessage(h, 0x0101, (IntPtr)0x0D, IntPtr.Zero);
                        PostMessage(h, 0x0111, (IntPtr)1, IntPtr.Zero);
                        Thread.Sleep(450);
                        if (FindDetectionModal() == IntPtr.Zero)
                            return;
                    }
                    return;
                }
                Thread.Sleep(400);
            }
        }

        // ===================== Instruções弹窗 =====================

        private const string HelpText =
"【快速上手】\n" +
"1. 打开启动器，在左侧切换四大分类，按需拨动开关或修改右侧数字。\n" +
"2. 点左下角「Aplicar e iniciar o jogo”即可生效。\n" +
"3. 游戏运行中随时可切回启动器修改，1~2 秒自动生效（祝福类在下一轮奖励生效）。\n" +
"4. 每次重新打开启动器都会恢复默认原版数值；常用搭配可用底部「方案库”保存（最多 5 套），下次点「Carregar plano”一键还原。\n" +
"5. 想回到纯净原版：退出游戏后点左侧「Restaurar arquivos originais”（首次应用会自动备份你的原脚本到 backups\\vanilla）。\n" +
"\n" +
"【快捷预设（左侧）】\n" +
"- 护肝预设：资源×3、零元购、无限重选、锤子可刷新、Ouro +3000，战斗保持原版。\n" +
"- 爽玩预设：伤害×5、攻速×2、移速×1.5、5 个祝福选项、必暴击、零元购、无限重选。\n" +
"- 初始预设：一键Todos回到原版默认值。\n" +
"\n" +
"【功能一览】\n" +
"1. Combate e sobrevivência\n" +
"- Atributos：玩家伤害/攻速/移速/信物成长/游戏速度倍率；祝福等级/显示数量/选1得N；开局送锤子、石榴/双重/随机升级等级（右上「Restaurar valores”仅重置数字）。\n" +
"- Sobrevivência e combate：无敌模式、Magia ilimitada、100% de chance de crítico、左上角HUD de estatísticas de dano em tempo real。\n" +
"- Atributos dos inimigos：敌人伤害/血量/攻速移速倍率、一击必杀（血量与速度对新刷敌人有效）。\n" +
"\n" +
"2. Bênçãos e deuses\n" +
"- Quantidade de bênçãos exibidas (3–10)：默认 3（原版一致）；4~5 张单列大卡，6~10 张双列均衡排布，随屏幕宽度自适应。\n" +
"- 祝福开关（初始全关）：强制英雄级、优先未获取、Priorizar bênçãos duplas；补位方式下拉可选：Não completar / Completar com melhorias existentes / 跨神 / 跨神+NPC / Preencher tudo (incluindo moedas)。\n" +
"- Escolha 1 bênção e receba N：点 1 张祝福会按当前选项优先级顺序额外拿满 N 张；对锤子界面同样按 N 生效。\n" +
"- 神明祈愿与屏蔽：点「祈愿神明”弹出列表指定只出该神；也可逐个屏蔽不想要的神（同时勾选时屏蔽优先，面板顶部会直接提示冲突）。\n" +
"- Selecionar bênçãos desejadas：最多选 5 个想要的祝福，该神出祝福时优先出现在选项中。点面板里的「查看祝福编号表”可按神明筛选、Pesquisar并双击自动填入。\n" +
"\n" +
"3. Recursos e reescolhas\n" +
"- 资源控制：Multiplicador de obtenção de recursos (não afeta valores definidos manualmente)、Ouro +N、零元购（商店与升级全免费）。\n" +
"- 一键全解锁（形态/装扮/音乐/清单）：解锁后无法回退，影响剧情体验，慎用！\n" +
"- 命运骰子：Dados extras no início da partida（开局加骰，游戏中改数字按差值增减）、无限重选（重选不扣骰子，不塞阿卡那牌）、锤子可刷新（仅允许锤子花 1 骰重选，不额外送骰子）。\n" +
"- 营地与养成：Afinidade ilimitada (libera as 25 cartas Arcanas)、种植秒熟、邮购与大锅秒成、Pesca automática (captura garantida ao tocar)。\n" +
"\n" +
"4. Detalhes dos recursos\n" +
"- 收录Ouro及Todos 96 种材料、Presentes、Sementes、Plantas、Minérios、Peixes、Itens de chefes（共 97 种）。\n" +
"- 通过本启动器启动游戏后，自动实时读取并显示你当前背包里的真实数量。\n" +
"- 直接修改某一项的数字，约 1 秒内把游戏里的该项资源直接改为你输入的数量（输入 0 即清零）；未改动过的项目不会动。\n" +
"\n" +
"【常见问题】\n" +
"- Jogo não está em execução时点「Aplicar e iniciar o jogo”部署并启动；游戏已运行时直接改开关和数字即可实时生效，无需再点启动。\n" +
"- 「+N”类资源在标题界面不会发放，进局后自动到账；想再发一次，把数字改小再改大即可。\n" +
"- 游戏大版本更新后如提示脚本不匹配，在 Steam 验证游戏文件完整性后重新点击应用即可。\n" +
"【控制方式】\n" +
"仅使用本启动器进行实时控制（已移除游戏内组合键输入系统，避免与启动器推送互相覆盖）。\n";

        private void ShowHelp()
        {
            var dlg = new Form();
            dlg.Text = "Instruções e descrição dos recursos";
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.None;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.ShowInTaskbar = false;
            dlg.ClientSize = new Size(760, 700);
            dlg.BackColor = C.BgTop;
            dlg.ForeColor = C.Parchment;
            dlg.Font = Ui.Sans(10F);
            dlg.Paint += (s, e) =>
            {
                using (var pen = new Pen(C.GoldDim, 1.2f))
                    e.Graphics.DrawRectangle(pen, 0, 0, dlg.Width - 1, dlg.Height - 1);
            };

            var bar = new TitleBar();
            bar.ShowMinimize = false;
            bar.SetBounds(1, 1, dlg.Width - 2, 34);
            dlg.Controls.Add(bar);

            var txt = new DarkTextViewer();
            txt.SetBounds(18, 46, 724, 592);
            txt.SetText(HelpText);
            dlg.Controls.Add(txt);

            var btn = new StoneButton();
            btn.Text = "Fechar";
            btn.Primary = true;
            btn.SetBounds(618, 650, 124, 36);
            btn.Font = Ui.Sans(10F, true);
            btn.Click += (s, e) => dlg.Close();
            dlg.Controls.Add(btn);
            dlg.AcceptButton = btn;
            dlg.CancelButton = btn;
            dlg.ActiveControl = btn;
            dlg.ShowDialog(this);
        }
    }
}
