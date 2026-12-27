哈迪斯2 · Inicializador de MODs Personalizados do Xiaoyu  Instruções
版本：v1.8.2  更新日期：2026-12-25
========================================

一、安装与快速上手
------------------
【安装位置（首次解压必看）】
把整个「HadesModLauncher”文件夹放进游戏根目录，也就是 Hades2.exe 所在目录：
  Steam\steamapps\common\Hades II\
放好后路径应为：
  Hades II\HadesModLauncher\哈迪斯2小余自选mod启动器.exe
（不能与 Content 文件夹混放，也不要直接双击压缩包里的 exe。）

【日常使用】
1. 双击「哈迪斯2小余自选mod启动器.exe”。
2. 在左侧切换四大分类，按需拨动开关或修改右侧数字。
3. Jogo não está em execução时，点左下角「Aplicar e iniciar o jogo”即可部署并进入游戏。
4. 游戏运行中也可切回启动器直接修改，约 1~2 秒自动同步（祝福类在下一轮奖励生效）。
5. 每次重新打开启动器都会恢复默认初始值；常用搭配可用底部「方案库”保存（最多 5 套），
   下次点「Carregar plano”一键回填。
6. 想回到纯净原版：退出游戏后点击左侧「Restaurar arquivos originais”（首次应用时会自动把你的原脚本备份到 backups\vanilla）。
7. 控制方式：仅通过本启动器实时控制（已移除游戏内组合键热键，避免与启动器互相覆盖）。


二、左侧快捷预设
----------------
- 护肝预设：资源×3、零元购、无限重选、锤子可刷新、Ouro +3000，战斗数值保持原版。
- 爽玩预设：伤害×5、攻速×2、移速×1.5、5 个祝福选项、必暴击、零元购、无限重选。
- 初始预设：一键Todos回到默认初始值（祝福开关TodosFechar）。


三、功能一览
------------
【1. Combate e sobrevivência】
- Atributos：玩家伤害/攻速/移速/Multiplicador de evolução das lembranças、游戏速度（全局时间加速，进程注入）；
  祝福初始等级/显示数量(3-10)/选1得N；开局送锤子、石榴/双重/随机升级等级（右上「Restaurar valores”仅重置数字）。
- Escolha 1 bênção e receba N：点 1 张祝福按界面当前优先级顺序依次额外拿满 N 张（不随机乱抽）；对锤子同样按 N 生效。
- Sobrevivência e combate：无敌模式、Magia ilimitada、100% de chance de crítico、左上角HUD de estatísticas de dano em tempo real。
- Atributos dos inimigos：敌人伤害/血量/攻速移速倍率、一击必杀（血量与速度对新刷敌人有效）。

【2. Bênçãos e deuses】
- Quantidade de bênçãos exibidas (3–10)：默认 3（与原版一致）；4~5 张为单列大卡，6~10 张为双列均衡排布，随屏幕宽度自适应。
- 祝福开关（初始全关）：Forçar bênçãos de raridade Heroica（普通Forçar bênçãos de raridade Heroica，双重祝福/锤子除外）、Priorizar bênçãos ainda não obtidas、
  Priorizar bênçãos duplas（需至少持有 2 个神且满足该双重祝福原版前置祝福条件才优先出现）。
- Método para completar bênçãos（下拉单选，默认「Não completar”）：Não completar / Completar com melhorias existentes / Completar com bênçãos de outros deuses / Outros deuses + NPCs / Preencher tudo (incluindo moedas)。
  「补位/升级卡级数”控制补位升级卡的级数。
- 神明祈愿与屏蔽：开启「祈愿神明”开关并选神（或直接下拉选神自动开启），指定只出该神；开局强制祝福池
  也会改为该神，游戏内实时切换会立即刷新当前未进祝福门图标（同房间相邻祝福门不重复同一神）。
  也可逐个屏蔽不想要的神（同一神明同时祈愿和屏蔽时屏蔽优先；面板顶部显示提示，冲突时红字提醒）。
- Selecionar bênçãos desejadas：最多指定 5 个心愿祝福，该神出祝福时优先出现在选项中。
  点「查看祝福编号表”可按神明筛选、关键词Pesquisar并双击自动填入（编号 1~131）。

【3. Recursos e reescolhas】
- 资源控制：资源获取倍率（仅放大后续获取，不影响Detalhes dos recursos精确设值）、Ouro +N（改大即补差值到账，不吃倍率）、
  零元购（商店与升级全免费）。
- Desbloquear tudo (aspectos, visuais, músicas e profecias)：解锁后无法回退，影响剧情体验，慎用！
- 命运骰子：Dados extras no início da partida（开局加骰，局内改数字按差值增减）、无限重选（重选不扣骰子，不塞阿卡那牌）、
  锤子可刷新（仅允许锤子花 1 骰重选，不额外送骰子）。
- 营地与养成：Afinidade ilimitada (libera as 25 cartas Arcanas)、种植秒熟、邮购与大锅秒成、Pesca automática (captura garantida ao tocar)。

【4. Detalhes dos recursos】
- 收录Ouro及Todos 96 种材料、Presentes、Sementes、Plantas、Minérios、Peixes、Itens de chefes（共 97 种，已剔除异常占位资源）。
- 通过本启动器启动游戏后，自动实时读取并显示背包真实数量（左侧开关列显示小菱形状态点，改值后亮起）。
- 直接修改数字，约 1 秒内把游戏里的该项资源直接设为你输入的数量（输入 0 即清零）；未改动的项目不会动。


四、方案库
----------
- 配好后输入Nome do plano，点「Salvar plano”（最多 5 套，同名覆盖）。
- 点方案列表选好方案，再点「Carregar plano”即可回填界面。


五、常见问题
------------
Q：什么时候需要点「Aplicar e iniciar o jogo”？
A：Jogo não está em execução时点它来部署并启动；游戏已经在运行时，直接改开关和数字就会实时生效，无需再点启动。

Q：「+N”类资源改了没立刻到账？
A：标题界面与加载画面不会发放，进入游戏局内会自动到账；想再发一次，先把数字改小再改大。

Q：跨神祝福命中时为什么看不到某个神？／祈愿和屏蔽同时勾了同一个神？
A：同一神明同时被祈愿和屏蔽时，按规则「屏蔽优先”，面板顶部与日志条会给出提示。

Q：怎么恢复纯净原版？
A：退出游戏，点左侧「Restaurar arquivos originais”，会把本机自动备份的脚本还原。若提示缺少备份（例如先改过文件再安装本工具），
   在 Steam 右键 Hades II → 属性 → 已安装文件 → 验证游戏文件完整性即可彻底恢复原版。

Q：游戏大版本更新后报错怎么办？
A：在 Steam 中验证游戏文件完整性（恢复原版脚本），再重新打开启动器点击应用即可。
