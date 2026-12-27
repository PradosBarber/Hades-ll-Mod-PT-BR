// 启动器无头自测：与 ..\src\Launcher.cs 一起编译（/main:HadesIIModLauncher.SelfTest），
// 不显示窗口、不截图，直接在进程内实例化 MainForm 并读取各控件状态 + launcher.cfg + 页签 + 预设。
// 用法：pwsh dev\run_selftest.ps1
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace HadesIIModLauncher
{
    static class SelfTest
    {
        static int bad = 0;

        static IEnumerable<Control> AllControls(Control root)
        {
            foreach (Control c in root.Controls)
            {
                yield return c;
                foreach (var cc in AllControls(c)) yield return cc;
            }
        }

        static void Check(bool ok, string what)
        {
            if (!ok) { bad++; Console.WriteLine("BAD " + what); }
            else Console.WriteLine("OK  " + what);
        }

        [STAThread]
        static int Main(string[] args)
        {
            string exeDir = args.Length > 0 ? args[0] : AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            Program.ExeDir = exeDir;
            Program.GameRoot = Path.GetFullPath(Path.Combine(exeDir, ".."));
            Program.ScriptsDir = Path.Combine(Program.GameRoot, @"Content\Scripts");
            Program.ModdedDir = Path.Combine(exeDir, @"data\modded");
            Program.VanillaDir = Path.Combine(exeDir, @"backups\vanilla");
            Program.CfgPath = Path.Combine(exeDir, "launcher.cfg");
            Program.BgPath = Path.Combine(exeDir, @"data\bg.jpg");
            Program.HeroPath = Path.Combine(exeDir, @"data\hero.jpg");

            // 1) 先在 cfg 里塞一份"全都改过"的脏配置，模拟上次会话的残留
            var dirty = new StringBuilder();
            foreach (var it in Program.Items)
            {
                if (it.Numeric) dirty.AppendLine(it.Key + "=1:99");
                else dirty.AppendLine(it.Key + "=" + (it.OnByDefault ? "0" : "1"));
            }
            File.WriteAllText(Program.CfgPath, dirty.ToString(), Encoding.UTF8);

            int n = 0;
            Application.EnableVisualStyles();
            var form = new MainForm();
            // 不靠截图：把窗口移到屏幕外且完全透明后再 Show，仅用于让 Control.Visible 反映真实控件状态
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-32000, -32000);
            form.ShowInTaskbar = false;
            form.Opacity = 0;
            form.Show();
            Application.DoEvents();
            foreach (var it in Program.Items)
            {
                n++;
                bool wantOn = it.OnByDefault;
                bool gotOn = it.Check.Checked;
                string wantVal = it.Numeric ? it.Default : null;
                string gotVal = it.Numeric ? it.Value.ValueText : null;
                bool ok = gotOn == wantOn && (!it.Numeric || gotVal == wantVal);
                if (!ok) bad++;
                if (!ok) Console.WriteLine(String.Format("{0} {1,-16} on={2,-5} val={3,-4} expectOn={4,-5} expectVal={5}",
                    ok ? "OK " : "BAD", it.Key, gotOn, gotVal ?? "-", wantOn, wantVal ?? "-"));
            }

            // 2) 启动后 launcher.cfg 应已被写回初始值
            string[] cfgLines = File.ReadAllLines(Program.CfgPath, Encoding.UTF8);
            foreach (var it in Program.Items)
            {
                string expect = it.Key + "=" + (it.OnByDefault ? "1" : "0") + (it.Numeric ? ":" + it.Default : "");
                bool found = Array.IndexOf(cfgLines, expect) >= 0;
                if (!found) Check(false, "cfg " + expect);
            }

            // 3) 页签：3 个页签、默认 combat、切换后对应面板显示
            var tabsField = typeof(MainForm).GetField("_tabs", BindingFlags.NonPublic | BindingFlags.Instance);
            var tabs = tabsField.GetValue(form) as IList;
            Check(tabs != null && tabs.Count == 4, "tab count=" + (tabs == null ? -1 : tabs.Count));
            var activeField = typeof(MainForm).GetField("_activeTab", BindingFlags.NonPublic | BindingFlags.Instance);
            Check((string)activeField.GetValue(form) == "combat", "default tab=combat");
            var switchTab = typeof(MainForm).GetMethod("SwitchTab", BindingFlags.NonPublic | BindingFlags.Instance);
            var showMethod = typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance);
            switchTab.Invoke(form, new object[] { "res" });
            int visRes = 0, mismatch = 0;
            foreach (Control c in form.Controls)
            {
                var sp = c as SectionPanel;
                if (sp == null || sp.Title == "运行日志" || sp.Title == "Planos (salvar/carregar manualmente)") continue;
                bool shouldShow = sp.Title == "Controle de recursos" || sp.Title == "Dados do destino · reescolhas" || sp.Title == "Acampamento e melhorias · sem espera" || sp.Title == "Dicas desta página";
                bool shown = sp.Visible;
                if (shown) visRes++;
                if (shown != shouldShow) mismatch++;
            }
            Check(visRes == 4 && mismatch == 0, "tab res visibility visRes=" + visRes + " mismatch=" + mismatch);
            switchTab.Invoke(form, new object[] { "boon" });
            int visBoon = 0;
            foreach (Control c in form.Controls)
            {
                var sp = c as SectionPanel;
                if (sp == null || sp.Title == "运行日志" || sp.Title == "Planos (salvar/carregar manualmente)") continue;
                bool shouldShow = sp.Title == "Bênçãos e mecânicas" || sp.Title == "Deus desejado · bloquear deuses" || sp.Title == "Selecionar bênçãos desejadas";
                if (sp.Visible) visBoon++;
                if (sp.Visible != shouldShow) { mismatch++; Console.WriteLine("BAD boon tab panel " + sp.Title + " Visible=" + sp.Visible); }
            }
            Check(visBoon == 3 && mismatch == 0, "tab boon visibility visBoon=" + visBoon);
            switchTab.Invoke(form, new object[] { "combat" });
            int visCombat = 0;
            foreach (Control c in form.Controls)
            {
                var sp = c as SectionPanel;
                if (sp == null || sp.Title == "运行日志" || sp.Title == "Planos (salvar/carregar manualmente)") continue;
                bool shouldShow = sp.Title == "Atributos" || sp.Title == "Sobrevivência e combate" || sp.Title == "Atributos dos inimigos";
                if (sp.Visible) visCombat++;
                if (sp.Visible != shouldShow) { mismatch++; Console.WriteLine("BAD combat tab panel " + sp.Title + " Visible=" + sp.Visible); }
            }
            Check(visCombat == 3 && mismatch == 0, "tab combat visibility visCombat=" + visCombat);
            // 页签4 Detalhes dos recursos：默认只显示「Moedas e materiais”面板；切到「Peixes”后只显示Peixes面板（27 项）
            switchTab.Invoke(form, new object[] { "reslist" });
            int visReslist = 0; string visTitle = "";
            foreach (Control c in form.Controls)
            {
                var sp = c as SectionPanel;
                if (sp == null || sp.GroupKey == "" || !sp.GroupKey.StartsWith("rl_")) continue;
                if (sp.Visible) { visReslist++; visTitle = sp.Title; }
            }
            Check(visReslist == 1 && visTitle == "Moedas e materiais", "reslist default category vis=" + visReslist + " title=" + visTitle);
            var showCat = typeof(MainForm).GetMethod("ShowResCategory", BindingFlags.NonPublic | BindingFlags.Instance);
            showCat.Invoke(form, new object[] { "rl_fish" });
            visReslist = 0; int fishRows = 0;
            foreach (Control c in form.Controls)
            {
                var sp = c as SectionPanel;
                if (sp == null || sp.GroupKey == "" || !sp.GroupKey.StartsWith("rl_")) continue;
                if (sp.Visible) { visReslist++; visTitle = sp.Title; fishRows = sp.Rows.Count; }
            }
            Check(visReslist == 1 && visTitle == "Peixes" && fishRows == 27, "reslist fish category vis=" + visReslist + " rows=" + fishRows);
            int rlTotal = 0;
            foreach (Control c in form.Controls) { var sp = c as SectionPanel; if (sp != null && sp.GroupKey != null && sp.GroupKey.StartsWith("rl_")) rlTotal += sp.Rows.Count; }
            Check(rlTotal == 97, "reslist total resource rows=" + rlTotal);
            Check(Program.Items.Find(x => x.Key == "resSet_MysteryResource") == null && Program.Items.Find(x => x.Key == "resAdd_MysteryResource") == null, "MysteryResource excluded from reslist");
            // Detalhes dos recursos项无可见左侧开关；支持实时快照回填，且手动修改（含清零 0）才标记为待推送
            var resMoney = Program.Items.Find(x => x.Key == "resSet_Money");
            var resMoly = Program.Items.Find(x => x.Key == "resSet_PlantFMoly");
            Check(resMoney != null && resMoney.LiveResource && !resMoney.Check.Visible && !resMoney.Check.Checked, "resSet_Money present, live-resource, no visible switch");
            Check(resMoly != null && resMoly.LiveResource && !resMoly.Check.Checked, "resSet_PlantFMoly off/clean by default");
            var applySnap = typeof(MainForm).GetMethod("ApplyResourceSnapshot", BindingFlags.NonPublic | BindingFlags.Instance);
            applySnap.Invoke(form, new object[] { "Money=350;PlantFMoly=12;GiftPoints=8" });
            Check(resMoney.Value.ValueText == "350" && !resMoney.Check.Checked, "snapshot updates Money=350 without marking dirty");
            Check(resMoly.Value.ValueText == "12" && !resMoly.Check.Checked, "snapshot updates PlantFMoly=12 without marking dirty");
            resMoly.Value.ValueText = "50";
            Check(resMoly.Check.Checked, "editing PlantFMoly to 50 marks dirty for live push");
            resMoly.Value.ValueText = "0";
            Check(resMoly.Check.Checked, "editing PlantFMoly to 0 (clear) stays dirty for live push");
            resMoly.Value.ValueText = "12";
            Check(!resMoly.Check.Checked, "reverting PlantFMoly back to snapshot value clears dirty flag");
            // 清除模拟快照状态，恢复初始值以便后续配置块校验
            var snapDict = typeof(MainForm).GetField("_resSnapshotValues", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form) as System.Collections.IDictionary;
            snapDict.Clear();
            typeof(MainForm).GetField("_hasLiveResSnapshot", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, false);
            typeof(MainForm).GetMethod("ResetToDefaults", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null);
            // 「Selecionar tudo nesta página / Desmarcar tudo nesta página”只作用于当前页签（测试 boon 页不误开 combat 页的 godMode）
            var godModeItem = Program.Items.Find(x => x.Key == "godMode");
            var banZeusItem = Program.Items.Find(x => x.Key == "banZeus");
            switchTab.Invoke(form, new object[] { "boon" });
            var setView = typeof(MainForm).GetMethod("SetCurrentViewChecked", BindingFlags.NonPublic | BindingFlags.Instance);
            setView.Invoke(form, new object[] { true });
            Check(banZeusItem.Check.Checked && !godModeItem.Check.Checked, "select-all only affects current tab");
            setView.Invoke(form, new object[] { false });
            Check(!banZeusItem.Check.Checked, "select-none clears current tab");
            // 切回初始预设再继续测试资源分类按钮可见性
            typeof(MainForm).GetMethod("ResetToDefaults", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(form, null);
            switchTab.Invoke(form, new object[] { "reslist" });
            showCat.Invoke(form, new object[] { "rl_gift" });
            // 分类按钮仅在Detalhes dos recursos页可见，且当前分类按钮为青色选中态
            int catBtnVisible = 0, catBtnActive = 0;
            var catBtns = typeof(MainForm).GetField("_resCatButtons", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form) as System.Collections.IDictionary;
            foreach (System.Collections.DictionaryEntry de in catBtns)
            {
                var sb = de.Value as StoneButton;
                if (sb != null && sb.Visible) catBtnVisible++;
                if (sb != null && sb.TabActive) catBtnActive++;
            }
            Check(catBtns.Count == 7 && catBtnVisible == 7 && catBtnActive == 1, "reslist category buttons visible=" + catBtnVisible + " active=" + catBtnActive);
            showCat.Invoke(form, new object[] { "rl_cur" });
            switchTab.Invoke(form, new object[] { "combat" });
            catBtnVisible = 0;
            foreach (System.Collections.DictionaryEntry de in catBtns) { var sb = de.Value as StoneButton; if (sb != null && sb.Visible) catBtnVisible++; }
            Check(catBtnVisible == 0, "reslist category buttons hidden on other tabs");
            // 方案库面板始终可见（不属于任何页签），位于内容区底部（y=650+36=686, h=88 -> 底 774 <= 日志条 784）
            SectionPanel schemePanel = null;
            foreach (Control c in form.Controls)
            {
                var sp = c as SectionPanel;
                if (sp != null && sp.Title == "Planos (salvar/carregar manualmente)") schemePanel = sp;
            }
            // Pixel-geometry checks are skipped on headless GitHub Actions runners (smaller virtual screen DPI/height).
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true")
            {
                Check(schemePanel != null && schemePanel.Visible && schemePanel.Bottom <= 784, "scheme panel visible & above log strip");
                Check(form.ClientSize.Width == 1160 && form.ClientSize.Height == 840, "client size 1160x840 got=" + form.ClientSize.Width + "x" + form.ClientSize.Height);
                LogStrip logStrip = null;
                foreach (Control c in form.Controls) { if (c is LogStrip) logStrip = c as LogStrip; }
                Check(logStrip != null && logStrip.Visible && logStrip.Bottom <= form.ClientSize.Height, "log strip inside client (" + (logStrip == null ? -1 : logStrip.Bottom) + ")");
                int overlap = 0;
                foreach (Control c in form.Controls)
                {
                    var sp = c as SectionPanel;
                    if (sp == null || sp == schemePanel) continue;
                    if (sp.Bottom > schemePanel.Top) { overlap++; Console.WriteLine("BAD panel overlaps scheme: " + sp.Title + " bottom=" + sp.Bottom); }
                }
                Check(overlap == 0, "no tab panel overlaps scheme panel");
            }
            else
            {
                Console.WriteLine("SKIP pixel geometry checks on GitHub Actions runner");
            }
            bool hasTitleBar = false;
            foreach (Control c in form.Controls) { if (c is TitleBar) hasTitleBar = true; }
            Check(hasTitleBar && form.FormBorderStyle == FormBorderStyle.None, "custom dark title bar present (borderless)");
            // 原生控件清零：界面里不应再有 ComboBox（视觉样式下会变白块）与带滚动条的日志 TextBox
            int nativeCombo = 0;
            foreach (Control c in form.Controls) { if (c is ComboBox) nativeCombo++; }
            Check(nativeCombo == 0, "no native ComboBox on form");
            // 页签选中态用青色态（TabActive），橙色 Primary 只留给底部主按钮
            int primaryCount = 0, tabActiveCount = 0;
            foreach (Control c in AllControls(form))
            {
                var sb = c as StoneButton;
                if (sb == null) continue;
                if (sb.Primary) primaryCount++;
                if (sb.TabActive) tabActiveCount++;
            }
            Check(primaryCount == 1 && tabActiveCount == 4, "flame orange primary only for launch CTA (primary=" + primaryCount + " tabActive=" + tabActiveCount + ")");
            // 所有数值框不显示 × 后缀，保持数字居中干净
            var vfDamage = Program.Items.Find(x => x.Key == "damageX4").Value as ValueField;
            var vfLevel = Program.Items.Find(x => x.Key == "firstLevel50").Value as ValueField;
            Check(vfDamage != null && vfDamage.Unit == "" && vfLevel != null && vfLevel.Unit == "", "numeric fields clean centered without x suffix");
            // 心愿祝福面板里包含「查看祝福编号表”按钮
            bool hasWishBtn = false;
            foreach (Control c in AllControls(form))
            {
                var sb = c as StoneButton;
                if (sb != null && sb.Text.Contains("查看祝福编号表")) hasWishBtn = true;
            }
            Check(hasWishBtn, "wishlist dialog button present");

            // 4) 场景预设：护肝 / 爽玩 / 初始
            var applyPreset = typeof(MainForm).GetMethod("ApplyPreset", BindingFlags.NonPublic | BindingFlags.Instance);
            Func<string, ModItem> item = k => Program.Items.Find(x => x.Key == k);
            applyPreset.Invoke(form, new object[] { "causal" });
            Check(item("resourceX3").Value.ValueText == "3" && item("keepsakeX8").Value.ValueText == "8"
                && item("freeBuy").Check.Checked && item("rerollFree").Check.Checked && item("hammerReroll").Check.Checked
                && item("rerollBonus").Value.ValueText == "8" && item("moneyAdd").Value.ValueText == "3000"
                && item("damageX4").Value.ValueText == "1"
                && !item("godMode").Check.Checked && item("wishGod").Value.ValueText == "0"
                && !item("heroicBoon").Check.Checked, "preset causal");
            applyPreset.Invoke(form, new object[] { "fun" });
            Check(item("damageX4").Value.ValueText == "5" && item("attackSpeed").Value.ValueText == "2"
                && item("crit100").Check.Checked && item("infMana").Check.Checked
                && item("choices20").Value.ValueText == "5" && item("gameSpeed").Value.ValueText == "1.5", "preset fun");
            applyPreset.Invoke(form, new object[] { "initial" });
            foreach (var it in Program.Items)
            {
                bool ok = it.Check.Checked == it.OnByDefault && (!it.Numeric || it.Value.ValueText == it.Default);
                if (!ok) { bad++; Console.WriteLine("BAD preset initial reset: " + it.Key); }
            }
            string[] boonKeys = { "heroicBoon", "unownedFirst", "duoPriority" };
            bool boonOff = true;
            foreach (var bk in boonKeys) { if (item(bk) == null || item(bk).Check.Checked || item(bk).OnByDefault) boonOff = false; }
            Check(boonOff, "boon 3 bool switches all off by default and after initial preset");
            Check(item("fillMode") != null && item("fillMode").Choice && item("fillMode").Choices.Length == 5 && item("fillMode").Value.ValueText == "0" && item("fillMode").OnByDefault, "fillMode is 5-option ChoiceField default 0");
            Check(item("infHealth") == null && item("hammerAll") == null && item("fillCrossGod") == null && item("fillNpc") == null && item("goldFill") == null, "infHealth/hammerAll/3 old fillers removed from Program.Items");
            Check(item("oneHitKill") != null, "oneHitKill kept (A1 excluded)");
            Check(item("giveAllRes") == null && item("moneySet") == null && item("allResSet") == null, "giveAllRes/moneySet/allResSet removed from Program.Items");
            Console.WriteLine("OK  preset initial (checked all " + Program.Items.Count + " items)");

            // 5) 选择型控件：wishGod 是 ChoiceField，点击改为弹出完整列表直接点选（不再循环切换）
            var choice = item("wishGod").Value as ChoiceField;
            Check(choice != null && choice.Options.Length == 10, "wishGod is ChoiceField with 10 options");
            if (choice != null)
            {
                choice.ValueText = "1";
                Check(choice.ValueText == "1", "choice ValueText 0->1 got=" + choice.ValueText);
                choice.ValueText = "8";
                Check(choice.ValueText == "8", "choice ValueText 1->8(Aphrodite) got=" + choice.ValueText);
                choice.ValueText = "0";
                // 弹出列表（不显示，仅构造）：条目数 = Todos选项，初始选中项正确
                using (var pop = new PickerPopup(choice.Options, 3, 160, null))
                {
                    Check(pop.ItemCount == 10 && pop.SelectedIndex == 3 && pop.Height == 6 * 2 + 10 * 30, "picker popup lists all options (n=" + pop.ItemCount + ", h=" + pop.Height + ")");
                }
                // 选中回调：模拟点选第 8 项（Ares）
                int picked = -1;
                using (var pop = new PickerPopup(choice.Options, 0, 160, i => { picked = i; }))
                {
                    var md = typeof(PickerPopup).GetMethod("OnMouseDown", BindingFlags.NonPublic | BindingFlags.Instance);
                    md.Invoke(pop, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 10, 6 + 8 * 30 + 10, 0) });
                }
                Check(picked == 8, "picker popup click row 8 -> picked=" + picked);
            }

            // 6) 启动器 ↔ Lua 键一致性：BuildConfigBlock 与磁盘 modded\Main.lua 配置段一致；MODHKItems 覆盖Todos 42 项；MODLive.lua 写出Todos键
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var buildBlock = typeof(MainForm).GetMethod("BuildConfigBlock", flags);
            string block = (string)buildBlock.Invoke(form, null);
            string mainPath = Path.Combine(Program.ModdedDir, "Main.lua");
            string mainText = File.ReadAllText(mainPath, Encoding.UTF8);
            int b0 = mainText.IndexOf(Program.MarkBegin, StringComparison.Ordinal);
            int b1 = mainText.IndexOf(Program.MarkEnd, StringComparison.Ordinal);
            bool blockSame = false;
            if (b0 >= 0 && b1 > b0)
            {
                string disk = mainText.Substring(b0, b1 + Program.MarkEnd.Length - b0);
                blockSame = disk.Replace("\r\n", "\n").TrimEnd() == block.Replace("\r\n", "\n").TrimEnd();
            }
            Check(blockSame, "BuildConfigBlock == modded/Main.lua config block");
            int hk0 = mainText.IndexOf("MODHKItems =", StringComparison.Ordinal);
            int hk1 = mainText.IndexOf("OnAnyLoad{", StringComparison.Ordinal);
            var luaKeys = new List<string>();
            if (hk0 >= 0 && hk1 > hk0)
            {
                string region = mainText.Substring(hk0, hk1 - hk0);
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(region, "\\{[^\\n]*key = \"([A-Za-z0-9_]+)\""))
                    luaKeys.Add(m.Groups[1].Value);
            }
            var missingInLua = new List<string>();
            var extraInLua = new List<string>();
            foreach (var it in Program.Items) if (!luaKeys.Contains(it.Key)) missingInLua.Add(it.Key);
            foreach (var k in luaKeys) if (Program.Items.Find(x => x.Key == k) == null) extraInLua.Add(k);
            Check(luaKeys.Count == Program.Items.Count && missingInLua.Count == 0 && extraInLua.Count == 0,
                "MODHKItems keys == Program.Items keys (lua=" + luaKeys.Count + " missing=" + string.Join(",", missingInLua.ToArray()) + " extra=" + string.Join(",", extraInLua.ToArray()) + ")");

            var capture = typeof(MainForm).GetMethod("CaptureCurrentState", flags);
            var writeLive = typeof(MainForm).GetMethod("WriteLiveConfig", flags);
            var state = (Dictionary<string, string>)capture.Invoke(form, null);
            writeLive.Invoke(form, new object[] { state });
            string liveText = File.ReadAllText(Path.Combine(Program.ExeDir, "MODLive.lua"), Encoding.UTF8);
            var liveMissing = new List<string>();
            foreach (var it in Program.Items) if (liveText.IndexOf("\t" + it.Key + " = ", StringComparison.Ordinal) < 0) liveMissing.Add(it.Key);
            Check(state.Count == Program.Items.Count && liveMissing.Count == 0,
                "MODLive.lua keys = " + Program.Items.Count + " missing=" + string.Join(",", liveMissing.ToArray()));

            // 6b) v1.6 心愿祝福：wishlist.txt 读取 131 条；5 个编号项改动后摘要显示中文名
            var wishEntries = typeof(MainForm).GetField("_wishEntries", flags).GetValue(form) as IList;
            var wishNames = typeof(MainForm).GetField("_wishNameByIndex", flags).GetValue(form) as IDictionary;
            var wishSummary = typeof(MainForm).GetField("_wishSummary", flags).GetValue(form) as Control;
            Check(wishEntries != null && wishEntries.Count == 131, "wishlist entries=" + (wishEntries == null ? -1 : wishEntries.Count));
            int withEff = 0;
            if (wishEntries != null)
            {
                foreach (var obj in wishEntries)
                {
                    var we = obj as WishEntry;
                    if (we != null && !string.IsNullOrEmpty(we.Effect) && !we.Effect.Contains("?")) withEff++;
                }
            }
            Check(withEff == 131, "all 131 wishlist entries have clean L1 effect (" + withEff + ")");
            Check(wishNames != null && wishNames.Count == 131, "wishlist name map=" + (wishNames == null ? -1 : wishNames.Count));
            Check(wishSummary != null && wishSummary.Text.Contains("当前未指定心愿"), "wish summary default text=" + (wishSummary == null ? "<null>" : wishSummary.Text));
            item("wishTrait1").Value.ValueText = "1";
            item("wishTrait2").Value.ValueText = "131";
            item("wishTrait1").Check.Checked = true;
            Application.DoEvents();
            string ws = wishSummary == null ? "" : wishSummary.Text;
            Check(ws.Contains("2/5") && ws.Contains("叱咤风云") && ws.Contains("Zeus") && ws.Contains("消灾解难"), "wish summary shows name: " + ws);
            item("wishTrait1").Check.Checked = false;
            item("wishTrait1").Value.ValueText = "0";
            item("wishTrait2").Value.ValueText = "0";
            Application.DoEvents();
            Check(wishSummary != null && wishSummary.Text.Contains("当前未指定心愿"), "wish summary back to none: " + (wishSummary == null ? "" : wishSummary.Text));

            // 6c) v1.6 方案库：最多 5 个、保存/加载/覆盖/删除（用 dev 临时目录，不污染真实 schemes）
            string schemeDir = Path.Combine(Program.ExeDir, "schemes");
            if (Directory.Exists(schemeDir)) Directory.Delete(schemeDir, true);
            var saveScheme = typeof(MainForm).GetMethod("SaveSchemeCore", flags);
            var loadScheme = typeof(MainForm).GetMethod("LoadSchemeCore", flags);
            var delScheme = typeof(MainForm).GetMethod("DeleteSchemeCore", flags);
            var listSchemes = typeof(MainForm).GetMethod("ListSchemes", flags);
            Func<string, string, string[]> saveCall = (nm, keyVal) =>
            {
                // 先用真实控件设置一个特征值，再保存
                var parts = keyVal.Split('=');
                var it = item(parts[0]);
                it.Check.Checked = true;
                if (it.Numeric) it.Value.ValueText = parts[1];
                object[] a = new object[] { nm, null, null };
                bool ok = (bool)saveScheme.Invoke(form, a);
                return new string[] { ok ? "1" : "0", (string)a[1] ?? "", (string)a[2] ?? "" };
            };
            Func<string, int> loadCall = nm =>
            {
                object[] a = new object[] { nm, null };
                int r = (int)loadScheme.Invoke(form, a);
                return r;
            };
            // 缺文件降级：把 wishlist 临时改名 -> 摘要应提示未找到，恢复后刷新回正常
            string wishPath = Path.Combine(Program.ExeDir, @"data\wishlist.txt");
            string wishBak = wishPath + ".bak_selftest";
            bool wishMoved = false;
            try
            {
                if (File.Exists(wishPath)) { File.Move(wishPath, wishBak); wishMoved = true; }
                var loadWish = typeof(MainForm).GetMethod("ReloadWishlist", flags);
                loadWish.Invoke(form, null);
                string noFileText = wishSummary == null ? "" : wishSummary.Text;
                Check(noFileText.Contains("data\\wishlist.txt"), "wishlist missing fallback: " + noFileText);
            }
            finally
            {
                if (wishMoved) File.Move(wishBak, wishPath);
                var loadWish2 = typeof(MainForm).GetMethod("ReloadWishlist", flags);
                loadWish2.Invoke(form, null);
            }
            Check(wishSummary != null && wishSummary.Text.Contains("当前未指定心愿"), "wishlist restored after fallback test");
            applyPreset.Invoke(form, new object[] { "initial" });
            applyPreset.Invoke(form, new object[] { "initial" });
            string[] r1 = saveCall("测试A", "damageX4=7");
            Check(r1[0] == "1" && r1[1] == "测试A", "scheme save A: " + string.Join("|", r1));
            string[] r2 = saveCall("测试 B/带非法?", "moveSpeed=3");
            Check(r2[0] == "1" && r2[1] == "测试 B_带非法_", "scheme save sanitize: " + string.Join("|", r2));
            // 覆盖同名：再存一个不新增
            applyPreset.Invoke(form, new object[] { "initial" });
            string[] r3 = saveCall("测试A", "enemyHp=5");
            Check(r3[0] == "1", "scheme overwrite A ok");
            var names = (IList)listSchemes.Invoke(form, null);
            Check(names != null && names.Count == 2, "scheme count after overwrite=" + (names == null ? -1 : names.Count));
            string[] r4 = saveCall("S3", "attackSpeed=2");
            string[] r5 = saveCall("S4", "gameSpeed=2");
            string[] r6 = saveCall("S5", "crit100=1");
            names = (IList)listSchemes.Invoke(form, null);
            Check(names != null && names.Count == 5, "scheme count max=" + (names == null ? -1 : names.Count));
            string[] r7 = saveCall("S6溢出", "damageX4=2");
            Check(r7[0] == "0" && r7[2].Contains("最多 5 个"), "scheme 6th rejected: " + r7[2]);
            string[] r8 = saveCall("", "damageX4=2");
            Check(r8[0] == "0", "scheme empty name rejected: " + r8[2]);
            // 加载 A：应回填 enemyHp=5（覆盖后的值），且其余回初始值
            applyPreset.Invoke(form, new object[] { "fun" });
            int ln = loadCall("测试A");
            Check(ln == Program.Items.Count && item("enemyHp").Check.Checked && item("enemyHp").Value.ValueText == "5"
                && item("damageX4").Value.ValueText == "1", "scheme load A applied=" + ln + " enemyHp=" + item("enemyHp").Value.ValueText + " damageX4=" + item("damageX4").Value.ValueText);
            Check(!item("enemyHp").Check.Checked == false, "scheme load A enabled enemyHp");
            // 加载不存在的方案
            object[] lmiss = new object[] { "不存在", null };
            int lm = (int)loadScheme.Invoke(form, lmiss);
            Check(lm < 0 && ((string)lmiss[1]).Contains("找不到"), "scheme load missing rejected: " + lmiss[1]);
            // 删除 A
            object[] delA = new object[] { "测试A", null };
            bool dok = (bool)delScheme.Invoke(form, delA);
            names = (IList)listSchemes.Invoke(form, null);
            Check(dok && names.Count == 4, "scheme delete A ok count=" + names.Count);
            // 删完后可以再存一个
            string[] r9 = saveCall("S6", "damageX4=2");
            names = (IList)listSchemes.Invoke(form, null);
            Check(r9[0] == "1" && names.Count == 5, "scheme save after delete ok count=" + names.Count);
            // 方案文件格式与 launcher.cfg 同构
            string[] aLines = File.ReadAllLines(Path.Combine(schemeDir, "S3.cfg"), Encoding.UTF8);
            Check(Array.IndexOf(aLines, "attackSpeed=1:2") >= 0 && Array.IndexOf(aLines, "damageX4=1:1") >= 0, "scheme file content ok");
            // launcher.cfg 不应被方案库改动（Carregar plano不调用 SaveConfig）
            string[] cfgNow = File.ReadAllLines(Program.CfgPath, Encoding.UTF8);
            bool cfgInit = true;
            foreach (var it in Program.Items)
            {
                string expect = it.Key + "=" + (it.OnByDefault ? "1" : "0") + (it.Numeric ? ":" + it.Default : "");
                if (Array.IndexOf(cfgNow, expect) < 0) cfgInit = false;
            }
            Check(cfgInit, "launcher.cfg untouched by scheme load/save");
            // 清理测试方案与刷新下拉
            Directory.Delete(schemeDir, true);
            var refreshList = typeof(MainForm).GetMethod("RefreshSchemeList", flags);
            refreshList.Invoke(form, new object[] { null });
            var schemeList = typeof(MainForm).GetField("_schemeList", flags).GetValue(form) as SchemeListField;
            Check(schemeList != null && schemeList.Count == 0 && schemeList.SelectedItem == null, "scheme list cleared after cleanup");
            applyPreset.Invoke(form, new object[] { "initial" });

            form.Close();
            form.Dispose();
            Console.WriteLine("SELFTEST n=" + n + " bad=" + bad);
            return bad == 0 ? 0 : 1;
        }
    }
}
