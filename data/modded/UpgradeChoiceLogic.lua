-- ===== MOD: BaseFormat 字号抬高到 22 =====
-- 引擎默认符号缩放最低 0.6（实测 19.5×0.6=11.7、21×0.6=12.6 两次断言），
-- 且存在不经过 Lua 钳制的文本框。把 BaseFormat 字号抬到 22：22×0.6=13.2>=13，
-- 任何用 BaseFormat 的文本无论谁创建、符号缩放多小都不踩断言。
-- 缩放屏的描述/数值行在 args 里显式给 FontSize，不受此影响。
if TextFormats and TextFormats.BaseFormat then
	TextFormats.BaseFormat.FontSize = 22
end
-- ===== MOD: 全局字号保险丝 =====
-- 引擎对任何文本框断言「字号×符号缩放 >= 13px”。不再逐屏猜钳制点，
-- 在创建入口统一兜底：低于线就抬符号缩放/字号，并打一条诊断便于定位。
-- 目标取 13.2 而非 13，避开浮点误差（13/fs*fs 可能等于 12.9999…）。
local MODRawCreateTextBox = CreateTextBox
local MODRawCreateTextBoxWithFormat = CreateTextBoxWithFormat
local function MODClampTextArgs( args )
	if type( args ) ~= "table" then return end
	local fmt = nil
	if type( args.Format ) == "string" then fmt = TextFormats[args.Format] end
	-- MOD: 数据脚本热重载会把 BaseFormat 字号重置回 19.5，故每次调用都持续抬到 22（22×0.6=13.2）
	if fmt and fmt.FontSize and fmt.FontSize < 22 then
		fmt.FontSize = 22
	end
	local fs = args.FontSize or ( fmt and fmt.FontSize )
	if fs == nil then return end
	local sym = args.TextSymbolScale
	if sym == nil and fmt then sym = fmt.TextSymbolScale end
	if sym == 0 then return end
	-- MOD: 断言实测 Context 为纯标点行「。,”，body 高度按 0.6em 算（19.5×0.6=11.7），
	-- 与符号缩放无关。故非缩放屏（符号缩放<1）字号不足 22 一律抬到 22（22×0.6=13.2）。
	if sym == nil then
		sym = 0.6
	end
	if sym < 1 and fs < 22 then
		args.FontSize = 22
		fs = 22
	end
	if fs < 13 then
		args.FontSize = 13
		fs = 13
	end
	-- MOD: 缩放屏保持小字号防压行，改抬符号缩放兜底纯标点行（13.2/0.75=17.6）。
	local need = 17.6 / fs
	if sym < need then
		args.TextSymbolScale = need
	end
end
-- MOD: 数据脚本热重载会把格式字号重置回 19.5，引擎直建的文本会读到旧值，故每次建屏前强抬所有格式。
function MODRaiseFormats()
	if not TextFormats then return end
	for _, f in pairs( TextFormats ) do
		if type( f ) == "table" and f.FontSize and f.FontSize < 22 then
			f.FontSize = 22
		end
	end
end
-- MOD: 屏级文本组件由 CreateScreenFromData 在引擎层直建，不走 CreateTextBox 保险丝；
-- 且引擎读的是 ComponentData.*.TextArgs（副标题字号 19、无符号缩放 → 吃引擎默认缩放踩 13px 断言）。
-- 建屏前递归修所有 TextArgs 与顶层文本表，补安全字号/符号缩放。
function MODSafeScreenTexts( screen )
	MODRaiseFormats()
	local function fix( ta )
		if type( ta ) ~= "table" or ta.TextSymbolScale == 0 then return end
		local cfs = ta.FontSize or 19.5
		local csym = ta.TextSymbolScale
		if ( csym == nil or csym < 1 ) and cfs < 22 then
			ta.FontSize = 22
			cfs = 22
		end
		if cfs < 13 then ta.FontSize = 13; cfs = 13 end
		ta.TextSymbolScale = math.max( csym or 0.8, 17.6 / cfs )
	end
	local function walk( t )
		if type( t ) ~= "table" then return end
		if t.TextArgs ~= nil then fix( t.TextArgs ) end
		for _, v in pairs( t ) do
			if type( v ) == "table" then walk( v ) end
		end
	end
	walk( screen.ComponentData )
	for _, comp in pairs( screen ) do
		if type( comp ) == "table" and ( comp.FontSize ~= nil or comp.Format ~= nil ) then
			fix( comp )
		end
	end
end
-- MOD: 中文标点前插 word joiner(U+2060)，禁止引擎在标点前断行，
-- 避免换行剩下纯标点行（断言 Context 实测为「。,”，纯标点行 body 高度按 0.6em 算踩 13px 线）。
local MOD_WJ = "\226\145\160"
function MODGluePunctuation( s )
	if type( s ) ~= "string" then return s end
	s = string.gsub( s, "\227\128\130", MOD_WJ .. "\227\128\130" )
	s = string.gsub( s, "\239\188\140", MOD_WJ .. "\239\188\140" )
	s = string.gsub( s, "\227\128\129", MOD_WJ .. "\227\128\129" )
	s = string.gsub( s, "\239\188\155", MOD_WJ .. "\239\188\155" )
	s = string.gsub( s, "\239\188\154", MOD_WJ .. "\239\188\154" )
	s = string.gsub( s, "\239\188\129", MOD_WJ .. "\239\188\129" )
	s = string.gsub( s, "\239\188\159", MOD_WJ .. "\239\188\159" )
	return s
end
-- MOD: 引擎在 C++ 层缓存格式字号，Lua 改 TextFormats 管不到引擎直建的组件实例；
-- 且描述换行可能剩下纯标点行（断言 Context 实测为「。,”），按 19.5 字号算_body_高度=11.7 踩线。
-- 故建屏后对每个文本组件实例 ModifyTextBox 强抬字号/符号缩放（实例层覆盖缓存）。
function MODFixCreatedTexts( screen )
	for name, comp in pairs( screen.Components or {} ) do
		if type( comp ) == "table" and comp.Id ~= nil and ( comp.FormatName ~= nil or comp.Format ~= nil or comp.Text ~= nil ) then
			local cd = screen.ComponentData and screen.ComponentData[name]
			local ta = cd and cd.TextArgs
			local top = type( screen[name] ) == "table" and screen[name] or nil
			local base = ( ta and ta.FontSize ) or ( top and top.FontSize ) or comp.FontSize or 22
			local fs = math.max( base, 22 )
			local baseSym = ( ta and ta.TextSymbolScale ) or ( top and top.TextSymbolScale ) or comp.TextSymbolScale or 0.8
			local sym = math.max( baseSym, 17.6 / fs )
			pcall( ModifyTextBox, { Id = comp.Id, FontSize = fs, TextSymbolScale = sym, AutoSetDataProperties = false } )
		end
	end
end
local MODRawCreateScreenFromData = CreateScreenFromData
function CreateScreenFromData( screen, componentData, args )
	local r = MODRawCreateScreenFromData( screen, componentData, args )
	pcall( MODFixCreatedTexts, screen )
	return r
end
function CreateTextBox( args )
	MODClampTextArgs( args )
	return MODRawCreateTextBox( args )
end
function CreateTextBoxWithFormat( args )
	MODClampTextArgs( args )
	return MODRawCreateTextBoxWithFormat( args )
end
-- ===== MOD END =====

function OpenUpgradeChoiceMenu( source, args )

	AltAspectRatioFramesShow()

	args = args or {}
	local upgradeName = source.Name
	-- Not allowed to quit after seeing otherwise hidden choices
	InvalidateCheckpoint()
	
	local screen = DeepCopyTable( ScreenData.UpgradeChoice )
	if args.OverwriteTableKeys ~= nil then
		OverwriteTableKeys( screen, args.OverwriteTableKeys )
	end
	-- MOD: 屏级文本组件（神标题/lore 副标题/重roll 等）由 CreateScreenFromData 在引擎层直接建，
	-- 不经过 Lua 的 CreateTextBox 保险丝。原版副标题字号 18 且无符号缩放，吃引擎默认 0.65 → 11.7px 断言。
	-- 故在建屏前给所有屏级文本组件补安全符号缩放/字号。
	MODSafeScreenTexts( screen )
	if args.ContextArtId ~= nil then
		screen.ComponentData.OlympusBackground = nil
	else
		local animationName = source.BackgroundAnimation
		if args.UseNarrativeContextArt or source.UseNarrativeContextArt then
			local roomData = RoomData[CurrentRun.CurrentRoom.Name] or CurrentRun.CurrentRoom
			if roomData.NarrativeContextArt ~= nil then
				animationName = roomData.NarrativeContextArt.."_In"
			end
		end
		screen.ComponentData.OlympusBackground.AnimationName = animationName
	end
	screen.Source = source
	ScreenAnchors.ChoiceScreen = screen
	if not IsEmpty( screen.CombatUIShowGroups ) then
		for i, flagName in pairs( screen.CombatUIShowGroups ) do
			ShowCombatUI( flagName )
		end
	end
	HideCombatUI( screen.Name )
	UnblockCombatUI( "PlayTextLines" )
	
	OnScreenOpened( screen )
	CreateScreenFromData( screen, screen.ComponentData, args )
	
	local components = screen.Components
	if source.Icon or source.DoorIcon then
		SetAnimation({ DestinationId = screen.Components.SourceIcon.Id, Name = source.Icon or source.DoorIcon })
	end

	if args.ContextArtId ~= nil then
		components.OlympusBackground = { Id = args.ContextArtId }
	end
	
	if HeroHasTrait( "PanelRerollMetaUpgrade" ) and not source.BlockReroll then
		screen.MovedRerollUIGroup = true
		RemoveFromGroup({ Id = ScreenAnchors.Reroll, Name = "Combat_UI" })
		AddToGroup({ Id = ScreenAnchors.Reroll, Name = "Combat_Menu_Overlay", DrawGroup = true })
		
		ModifyTextBox({ Id = components.RerollIcon.Id, Text = CurrentRun.NumRerolls, AutoSetDataProperties = false, })
		SetAlpha({ Id = components.RerollIcon.Id, Duration = HUDScreen.FadeInDuration, Fraction = ConfigOptionCache.HUDOpacity })

	end
	source.HasExchange = HasExchangeOnLoot( source )
	UpgradeChoiceScreenOpenStartPresentation( screen, source )
	ToggleCombatControl({"Attack3"}, true, screen.Name )
	for weaponName, v in pairs( WeaponSetLookups.HeroSecondaryWeaponsLinked ) do
		if MapState.EquippedWeapons[weaponName] then
			SetWeaponProperty({ WeaponName = weaponName, DestinationId = CurrentRun.Hero.ObjectId, Property = "Enabled", Value = false })
		end
	end
	
	SetPlayerInvulnerable("BoonMenuOpen")
	--CurrentRun.Hero.ExclusiveOnHitFunctionName = "UpgradeChoiceRetaliate"
	SetConfigOption({ Name = "UseOcclusion", Value = false })
	SetConfigOption({ Name = "ExclusiveInteractGroup", Value = nil })

	screen.SubjectName = upgradeName
	screen.ButtonGroupName = args.ButtonGroupName
	screen.PurchaseAnimationGroupName = args.PurchaseAnimationGroupName

	waitUnmodified(0.25)

	if components.ShopLighting ~= nil then
		SetColor({ Id = components.ShopLighting.Id, Color = source.LightingColor })
	end
	if components.ShopLightingMelFace ~= nil then
		SetColor({ Id = components.ShopLightingMelFace.Id, Color = source.LightingColor })
	end
	SetColor({ Id = components.ShopBackgroundGradient.Id, Color = source.LightingColor })
	if source.BackgroundColor ~= nil then
		SetColor({ Id = components.ShopBackgroundDim.Id, Color = source.BackgroundColor })
	end

	ModifyTextBox({ Id = components.TitleText.Id, Text = source.MenuTitle })


	if CurrentRun.LootTypeHistory then
		RandomSynchronize( CurrentRun.LootTypeHistory[upgradeName] )
	else
		RandomSynchronize()
	end

	if source.FlavorTextIds ~= nil then
		local flavorText = GetRandomValue( source.FlavorTextIds )
		ModifyTextBox({ Id = components.FlavorText.Id, Text = MODGluePunctuation( flavorText )})
	end
	
	screen.KeepOpen = true
	CreateBoonLootButtons( screen, source, nil, args )
	
	-- Short delay to let animations finish and prevent accidental input
	waitUnmodified(0.5)

	HandleScreenInput( screen )

end

-- ===== MOD: NPC 强化来源（四个 NPC 形态的神 + Arachne/Circe/Echo/Icarus/Medea/Narcissus） =====
-- 这些强化挂在 UnitSetData 的单位数据 Traits 字段里，不在 LootData，所以Completar com bênçãos de outros deuses要单独收进来。
MODNpcUpgradeSets =
{
	"NPC_Arachne", "NPC_Artemis", "NPC_Athena", "NPC_Circe", "NPC_Dionysus",
	"NPC_Echo", "NPC_Hades", "NPC_Icarus", "NPC_Medea", "NPC_Narcissus",
}

function MODGetNpcUpgradeTraitLookup()
	if MODNpcUpgradeTraitLookup then
		return MODNpcUpgradeTraitLookup
	end
	if not UnitSetData then
		return {}
	end
	local lookup = {}
	for _, setName in ipairs( MODNpcUpgradeSets ) do
		local unitSet = UnitSetData[setName]
		if unitSet then
			for _, unitData in pairs( unitSet ) do
				if type( unitData ) == "table" and unitData.Traits then
					for _, traitName in ipairs( unitData.Traits ) do
						local traitData = TraitData[traitName]
						-- 只要真正带稀有度、且不是隐藏/调试用的强化（例如 EchoLastReward 这种就没有 RarityLevels）
						if traitData and traitData.RarityLevels and not traitData.Hidden and not traitData.DebugOnly then
							lookup[traitName] = true
						end
					end
				end
			end
		end
	end
	MODNpcUpgradeTraitLookup = lookup
	return lookup
end

function CreateBoonLootButtons( screen, lootData, reroll, args )

	local components = screen.Components
	local upgradeName = lootData.Name
	local upgradeChoiceData = LootData[upgradeName]
	local upgradeOptions = lootData.UpgradeOptions
	if upgradeOptions == nil then
		SetTraitsOnLoot( lootData )
		upgradeOptions = lootData.UpgradeOptions
	elseif lootData.StackOnly then
		local hasAllOptions = true
		for i, data in pairs( upgradeOptions ) do
			if not data.ItemName or not HeroHasTrait( data.ItemName ) then
				hasAllOptions = false
				break
			end
		end
		if not hasAllOptions then
			SetTraitsOnLoot( lootData )
			upgradeOptions = lootData.UpgradeOptions
		end
	end
	if not lootData.StackNum then
		lootData.StackNum = 1
	end
	if not reroll then
		if lootData.StackOnly then
			local modPomLevels = MODNum( "pomPlus4", 1 )
			if modPomLevels ~= false then
				modPomLevels = math.max( 1, math.floor( modPomLevels ) )
				lootData.StackNum = lootData.StackNum + ( modPomLevels - 1 ) -- MOD: 石榴每次升 N 级（启动器可调）
			end
		end

		if IsFateValid() then 
			lootData.StackNum = lootData.StackNum + GetTotalHeroTraitValue("FatedPomLevelBonus")
		end
	end
	local tooltipData = {}

	local firstOption = true

	-- ===== MOD: Método para completar bênçãos fillMode（0 Não completar / 1 Completar com melhorias existentes / 2 跨神 / 3 跨神+NPC / 4 全补满） =====
	local modFillMode = 0
	if MODConfig ~= nil and type( MODConfig.fillMode ) == "number" then
		modFillMode = math.floor( MODConfig.fillMode )
	end
	local modNumChoices = CalcNumLootChoices( lootData )
	local modIsGodLoot = lootData.GodLoot or lootData.TreatAsGodLootByShops or lootData.Name == "HermesUpgrade"
	-- MOD: 锤子（WeaponUpgrade）的候选是「每把武器固定 12 个”的一次性强化，池子有限。
	-- 以前Não completar，前几次锤子把池子吃光后，后来的锤子界面就只剩 3 个选项。这里让它也走补位流程。
	local modIsHammerLoot = lootData.Name == "WeaponUpgrade"
	local modFillCrossGod = ( modFillMode >= 2 )
	local modFillNpc = ( modFillMode == 3 or modFillMode == 4 )
	if not lootData.StackOnly and TableLength( upgradeOptions ) < modNumChoices and modIsGodLoot and ( modFillCrossGod or modFillNpc ) then
		local modUsedNames = {}
		for _, modOption in ipairs( upgradeOptions ) do
			if modOption.ItemName then
				modUsedNames[modOption.ItemName] = true
			end
		end
		local modStandardFresh, modStandardSeen = {}, {}
		local modNpcFresh, modNpcSeen = {}, {}
		local function MODAddCrossGodCandidate( traitName, modIsNpc )
			local traitData = TraitData[traitName]
			if not traitData or modUsedNames[traitName] or HeroHasTrait( traitName ) or not IsTraitEligible( traitData ) then
				return
			end
			-- 槽位类祝福（法术/冲刺替换等）与已持有祝福同槽时不补，避免槽位冲突
			if traitData.Slot ~= nil and HeroSlotFilled( traitData.Slot ) then
				return
			end
			-- 信物（AthenaEncounterKeepsake 等）不是祝福：它们的提示文字依赖遭遇线程写进去的
			-- BlessingRarityBonus，当普通祝福显示时这个值是 nil/表，会崩在 Rarity 格式化里。
			if TraitSetData and TraitSetData.Keepsakes and TraitSetData.Keepsakes[ traitName ] then
				return
			end
			if TraitRequirements[traitName] and not HasTraitRequirements( traitName ) then
				return
			end
			-- 跳过依赖会话数据的强化：例如 Circe 的 DoubleFamiliarTrait 需要
			-- SessionMapState.OldFamiliarTrait / NewFamiliarTrait，只有她的界面才会设置，
			-- 直接塞进别的祝福界面会在 CreateUpgradeChoiceButton 里索引 nil 崩溃。
			if traitData.MergeTooltipDataFromSession then
				for _, sessionKey in pairs( traitData.MergeTooltipDataFromSession ) do
					if not ( SessionMapState and SessionMapState[ sessionKey ] ) then
						return
					end
				end
			end
			-- 该神的祝福将出现在选择界面（立绘/语音等），提前载入其资源包与语音包
			MODEnsureTraitLootLoaded( traitName, false )
			modUsedNames[traitName] = true
			local crossRarity = "Common"
			if traitData.RarityLevels then
				if traitData.RarityLevels.Heroic then
					crossRarity = "Heroic"
				elseif not traitData.RarityLevels.Common then
					for rarityName in pairs( TraitRarityData.RarityValues ) do
						if traitData.RarityLevels[rarityName] then
							crossRarity = rarityName
							break
						end
					end
				end
			end
			local modOption = { ItemName = traitName, Type = "Trait", Rarity = crossRarity, MODForceGodStack = true }
			local modSeen = GameState.TraitsTaken and GameState.TraitsTaken[traitName]
			if modIsNpc then
				if modSeen then
					table.insert( modNpcSeen, modOption )
				else
					table.insert( modNpcFresh, modOption )
				end
			else
				if modSeen then
					table.insert( modStandardSeen, modOption )
				else
					table.insert( modStandardFresh, modOption )
				end
			end
		end
		for otherName, otherLoot in pairs( LootData ) do
			-- MOD: 已被玩家屏蔽的神（MODGodLootBanned）绝不参与Completar com bênçãos de outros deuses，避免绕过屏蔽出现该神祝福
			if otherName ~= lootData.Name and type( otherLoot ) == "table" and otherLoot.GodLoot and not otherLoot.DebugOnly and otherLoot.Traits
				and not ( MODGodLootBanned ~= nil and MODGodLootBanned( otherName ) ) then
				for _, traitName in ipairs( otherLoot.Traits ) do
					MODAddCrossGodCandidate( traitName, false )
				end
			end
		end
		-- MOD: 不走 LootData 的 NPC 神 / NPC 强化单独进第二档
		for traitName in pairs( MODGetNpcUpgradeTraitLookup() ) do
			MODAddCrossGodCandidate( traitName, true )
		end
		-- 第一档：其他常规神的祝福（先用没拿过的，再用以前拿过的）
		if modFillCrossGod then
			while TableLength( upgradeOptions ) < modNumChoices and ( not IsEmpty( modStandardFresh ) or not IsEmpty( modStandardSeen ) ) do
				local modPool = modStandardFresh
				if IsEmpty( modPool ) then
					modPool = modStandardSeen
				end
				table.insert( upgradeOptions, table.remove( modPool, RandomInt( 1, #modPool ) ) )
			end
		end
		-- 第二档：常规神Todos拿完之后，才轮到 NPC 神 / NPC 强化
		if modFillNpc then
			while TableLength( upgradeOptions ) < modNumChoices and ( not IsEmpty( modNpcFresh ) or not IsEmpty( modNpcSeen ) ) do
				local modPool = modNpcFresh
				if IsEmpty( modPool ) then
					modPool = modNpcSeen
				end
				table.insert( upgradeOptions, table.remove( modPool, RandomInt( 1, #modPool ) ) )
			end
		end
	end

	-- ===== MOD: 不足固定数量时，用「已有祝福升级（可调等级）”补满，保证每次都刚好 modNumChoices 个 =====
	local modFillLevels = MODNum( "upgradeFill", 1 )
	if modFillLevels ~= false then
		modFillLevels = math.max( 1, math.floor( modFillLevels ) )
	end
	if modFillLevels ~= false and ( modFillMode == 1 or modFillMode == 4 ) and ( modIsGodLoot or modIsHammerLoot or lootData.StackOnly ) and TableLength( upgradeOptions ) < modNumChoices then
		local modExistingNames = {}
		for _, modOption in ipairs( upgradeOptions ) do
			if modOption.ItemName then
				modExistingNames[ modOption.ItemName ] = true
			end
		end
		local modUpgradeCandidates = {}
		for _, modTrait in ipairs( CurrentRun.Hero.Traits ) do
			if not modExistingNames[ modTrait.Name ] and not modTrait.BlockStacking and modTrait.RemainingUses == nil then
				local modTraitData = TraitData[ modTrait.Name ]
				local modUsable = modTraitData and modTraitData.RarityLevels and not modTraitData.Hidden and not modTraitData.DebugOnly
				-- MOD: 锤子界面只补「已经拿到的锤子 +4 级”，不要把祝福混进锤子选项里
				if modUsable and modIsHammerLoot and not modTraitData.IsHammerTrait then
					modUsable = false
				end
				-- 已装备的信物不是可升级祝福：对 AthenaEncounterKeepsake 调 GetProcessedTraitData 会读到
				-- 还没被遭遇线程写入的 BlessingRarityBonus，格式化成稀有度时 nil 崩溃。
				if modUsable and TraitSetData and TraitSetData.Keepsakes and TraitSetData.Keepsakes[ modTrait.Name ] then
					modUsable = false
				end
				if modUsable and modTraitData.MergeTooltipDataFromSession then
					for _, sessionKey in pairs( modTraitData.MergeTooltipDataFromSession ) do
						if not ( SessionMapState and SessionMapState[ sessionKey ] ) then
							modUsable = false
							break
						end
					end
				end
				if modUsable then
					-- 用和 GetAllUpgradeableGodTraits 一样的办法判断"还能不能升"
					local modStart = modTrait.StackNum or 1
					-- MOD: 某些强化的 Tooltip 依赖运行时才有的报表值（信物、遭遇强化等），
					-- 处理时可能抛错。用 pcall 包住，出错就当作"不可升级"跳过，不能让整个界面崩掉。
					local modChecked, modCanUpgrade = pcall( function()
						local modUpgraded = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = modTrait.Name, Rarity = modTrait.Rarity, StackNum = modStart + modFillLevels })
						ExtractValues( CurrentRun.Hero, modUpgraded, modUpgraded )
						if not modTrait.ExtractData then
							ExtractValues( CurrentRun.Hero, modTrait, modTrait )
						end
						local modSameValues = true
						for key, value in pairs( modUpgraded.ExtractData or {} ) do
							if modTrait.ExtractData ~= nil and modTrait.ExtractData[ key ] ~= value then
								modSameValues = false
								break
							end
						end
						return not modSameValues
					end )
					-- MOD: 攻速广播类祝福已到等级上限就不再作为「已有祝福升级”候选出现
					if modChecked and modCanUpgrade
						and not ( MODTraitHasSpeedBroadcast( modTrait.Name ) and ( modStart or 1 ) >= ( MOD_SPEED_TRAIT_MAX_LEVEL or 5 ) ) then
						table.insert( modUpgradeCandidates, { ItemName = modTrait.Name, Type = "Trait", Rarity = modTrait.Rarity, MODIsUpgrade = true, MODStackNum = modFillLevels } )
					end
				end
			end
		end
		while TableLength( upgradeOptions ) < modNumChoices and not IsEmpty( modUpgradeCandidates ) do
			table.insert( upgradeOptions, table.remove( modUpgradeCandidates, RandomInt( 1, #modUpgradeCandidates ) ) )
		end
	end
	-- ===== MOD END =====

	-- ===== MOD: 连可升级的祝福都没有时，才用Ouro把数量补到固定值 =====
	-- MOD: 锤子界面不补Ouro（锤子池子总共只有 12 个，第一次锤子就可能少于 14 个），
	-- 宁可这一屏少几张卡，也不要在锤子选项里混进Ouro。
	if modFillMode == 4 and ( modIsGodLoot or modIsHammerLoot or lootData.StackOnly ) and not modIsHammerLoot and TableLength( upgradeOptions ) < modNumChoices then
		while TableLength( upgradeOptions ) < modNumChoices do
			table.insert( upgradeOptions, { ItemName = "FallbackGold", Rarity = "Common" } )
		end
	end
	if IsEmpty( upgradeOptions ) then
		table.insert(upgradeOptions, { ItemName = "FallbackGold", Rarity = "Common" })
	end
	-- ===== MOD: 强制英雄级最终兜底（覆盖已缓存选项/Completar com bênçãos de outros deuses/重选后的选项；排除石榴升级、锤子、双重祝福）=====
	if ( MODConfig == nil or MODConfig.heroicBoon ~= false ) and not lootData.StackOnly and lootData.Name ~= "TalentDrop" and lootData.Name ~= "StackUpgrade" then
		for _, itemData in ipairs( upgradeOptions ) do
			if itemData ~= nil and itemData.Type == "Trait" and not itemData.MODIsUpgrade then
				local modHeroicTraitData = TraitData[ itemData.ItemName ]
				if modHeroicTraitData ~= nil and not modHeroicTraitData.IsHammerTrait and not modHeroicTraitData.IsDuoBoon
					and modHeroicTraitData.RarityLevels ~= nil and modHeroicTraitData.RarityLevels.Heroic ~= nil then
					itemData.Rarity = "Heroic"
				end
			end
		end
	end
	-- ===== MOD END =====

	lootData.UpgradeOptions = upgradeOptions

	-- ===== MOD: 祝福显示数量 3~10 卡片布局（自适应 ScreenWidth / 分档行列 / 字号行高协调 / 防重叠截断）
	-- 分档：
	--   3 选：1 列 × 3 行，scale=1，位置/字号/间距/引言与原版一致（中心 y = 350, 606, 862）。
	--   4 选：1 列 × 4 行（大卡，scale ~0.95）；5 选：1 列 × 5 行（自上而下顺序不打乱）。
	--   6~10 选：2 列（左列先排满 rowsPerCol，右列按自身行数围绕同一中心垂直居中：6=3+3, 7=4+3, 8=4+4, 9=5+4, 10=5+5）。
	-- 排版原则：
	--   卡框/图标按 cardScale 等比缩放；文字采用统一清晰字号（标题/稀有度 19~22、描述/数值 18.5）并显式 TextSymbolScale=1.0，
	--   使全局字号保险丝（MODClampTextArgs）100% 原样放行，不会把框缩小后的文字强行顶回 22px 或放大符号导致换行暴增。
	--   文本框宽度给足像素并限制在卡框右内缘之内，中文每行约 36~42 字，描述稳定 1~2 行；数值行距固定大于行高，互不压字。
	screen.MODButtonCount = math.max( 1, math.min( 10, TableLength( upgradeOptions ) ) )
	if not screen.MODLayoutOrig then
		local orig = { Text = {}, Scalar = {} }
		orig.TextKeys = { "TitleText", "RarityText", "CostText", "DescriptionText", "StatLineLeft", "StatLineRight", "FlavorText" }
		orig.TextFields = { "FontSize", "OffsetX", "OffsetY", "Width", "LineSpacingBottom", "TextSymbolScale" }
		orig.ScalarKeys = { "LineHeight", "ButtonSpacingY", "ButtonOffsetX", "IconOffsetX", "IconOffsetY", "PinOffsetX", "PinOffsetY", "QuestIconOffsetX", "QuestIconOffsetY", "ExchangeIconOffsetX", "ExchangeIconOffsetY", "BonusIconOffsetX", "BonusIconOffsetY", "SpellDuoIconOffsetX", "SpellDuoIconOffsetY", "PoseidonDuoIconOffsetX", "PoseidonDuoIconOffsetY", "TooltipOffsetX" }
		for _, k in ipairs( orig.TextKeys ) do
			orig.Text[k] = {}
			if screen[k] then
				for _, f in ipairs( orig.TextFields ) do orig.Text[k][f] = screen[k][f] end
			end
		end
		for _, k in ipairs( orig.ScalarKeys ) do orig.Scalar[k] = screen[k] end
		orig.IconScale = screen.Icon and screen.Icon.Scale
		orig.FrameScale = screen.Frame and screen.Frame.Scale
		orig.ExchangeSymbol = screen.ExchangeSymbol and { OffsetX = screen.ExchangeSymbol.OffsetX, OffsetY = screen.ExchangeSymbol.OffsetY, Scale = screen.ExchangeSymbol.Scale } or {}
		orig.ElementIcon = screen.ElementIcon and { XShift = screen.ElementIcon.XShift, YShift = screen.ElementIcon.YShift, Scale = screen.ElementIcon.Scale } or {}
		screen.MODLayoutOrig = orig
	end
	-- 每次先还原原版快照，避免同屏 reroll 累积缩放误差
	do
		local orig = screen.MODLayoutOrig
		for _, k in ipairs( orig.TextKeys ) do
			if screen[k] then
				for _, f in ipairs( orig.TextFields ) do screen[k][f] = orig.Text[k][f] end
			end
		end
		for _, k in ipairs( orig.ScalarKeys ) do screen[k] = orig.Scalar[k] end
		if screen.Icon then screen.Icon.Scale = orig.IconScale end
		if screen.Frame then screen.Frame.Scale = orig.FrameScale end
		if screen.ExchangeSymbol then
			screen.ExchangeSymbol.OffsetX = orig.ExchangeSymbol.OffsetX
			screen.ExchangeSymbol.OffsetY = orig.ExchangeSymbol.OffsetY
			screen.ExchangeSymbol.Scale = orig.ExchangeSymbol.Scale
		end
		if screen.ElementIcon then
			screen.ElementIcon.XShift = orig.ElementIcon.XShift
			screen.ElementIcon.YShift = orig.ElementIcon.YShift
			screen.ElementIcon.Scale = orig.ElementIcon.Scale
		end
	end

	local modCount = screen.MODButtonCount
	local origLayout = screen.MODLayoutOrig
	local screenW = ScreenWidth or 1920
	local screenCX = ScreenCenterX or ( screenW / 2 )
	local screenCY = ScreenCenterY or 540
	local colCount = 1
	local rowsPerCol = modCount
	if modCount > 5 then
		colCount = 2
		rowsPerCol = math.ceil( modCount / 2 )
	end

	screen.MODBaseSpacing = origLayout.Scalar.ButtonSpacingY or 256
	screen.MODColumnCount = colCount
	screen.MODRowsPerCol = rowsPerCol
	screen.MODColumnSpacing = 0

	if modCount <= 3 then
		-- 3 选（含不足 3 选）：完全保持原版几何与字号
		screen.MODCardScale = 1
		screen.MODCenterX = screenCX - 355
		screen.MODBlockOffsetY = 66
	else
		local topLimit = 172      -- 副标题（中心 y≈125，字底约 145）下方留足间距
		local bottomLimit = 962   -- 底部动作栏（y=984）上方
		local availHeight = bottomLimit - topLimit
		local blockCenterY = ( topLimit + bottomLimit ) / 2

		-- 横向安全区随 ScreenWidth 自适应：16:9 取 [110, 1880]，窄屏收缩进屏幕内，宽屏不偏离视觉中心
		local visLeft = ( screenW >= 1760 ) and 110 or 40
		local visRight = math.min( screenW - 40, 1880 )
		if visRight - visLeft < 640 then
			visLeft = 30
			visRight = math.max( visLeft + 640, screenW - 30 )
		end
		local availWidth = visRight - visLeft

		local cardOrigWidth = 1140
		local colGap = ( availWidth < 1500 ) and 28 or 36
		local horizontalScale = 1
		if colCount == 2 then
			horizontalScale = ( ( availWidth - colGap ) / 2 ) / cardOrigWidth
		end
		local pitch = availHeight / rowsPerCol
		-- 纵向保护：按「标题+2行描述+2数值”模型高度 136 预留至少 20px 卡间净隙
		local verticalScale = math.min( 1, ( pitch - 20 ) / 136 )
		local cardScale = math.max( 0.42, math.min( 0.95, horizontalScale, verticalScale ) )

		local cardSpacingX = cardOrigWidth * cardScale + colGap
		local blockCenterX = ( visLeft + visRight ) / 2
		if colCount == 1 then
			-- 单列卡框中心对齐原版 3 选视觉中心（screenCX + 80），并夹在安全区内
			blockCenterX = math.min( screenCX + 80, visRight - cardOrigWidth * cardScale / 2 )
			blockCenterX = math.max( visLeft + cardOrigWidth * cardScale / 2, blockCenterX )
		end

		screen.MODCardScale = cardScale
		screen.ButtonSpacingY = pitch
		screen.MODColumnSpacing = ( colCount > 1 ) and cardSpacingX or 0
		-- 卡框中心 = purchaseButton.X + 85*cardScale，purchaseButton.X = itemLocationX + ButtonOffsetX
		screen.MODCenterX = blockCenterX - 85 * cardScale - ( screen.ButtonOffsetX or 350 )
		screen.MODBlockOffsetY = blockCenterY - screenCY

		-- 文字统一样式：字体族/字重格式沿用原版 Format，仅设协调字号与 TextSymbolScale=1.0（保险丝透明放行）
		local titleFS = math.floor( math.max( 19, math.min( 22, 27 * cardScale ) ) )
		local descFS = 18.5
		local descLeftX = -420 * cardScale
		local maxTextWidth = ( 611 - ( -420 ) ) * cardScale   -- 文字右缘不超过卡框右内缘 +611*cardScale

		local function MODSetTextStyle( textArgs, fontSize, keepOffsetY )
			if not textArgs then return end
			textArgs.FontSize = fontSize
			textArgs.TextSymbolScale = 1.0
			textArgs.OffsetX = textArgs.OffsetX * cardScale
			if not keepOffsetY and textArgs.OffsetY ~= nil then
				textArgs.OffsetY = textArgs.OffsetY * cardScale
			end
			if textArgs.Width ~= nil then
				textArgs.Width = math.min( textArgs.Width, maxTextWidth )
			end
		end

		-- 标题/稀有度：框宽充足防截断
		if screen.TitleText then
			screen.TitleText.OffsetY = -58 * cardScale
			screen.TitleText.Width = math.min( ( screen.TitleText.Width or 900 ) * cardScale, 820 )
		end
		MODSetTextStyle( screen.TitleText, titleFS, true )
		-- 稀有度为右对齐锚点（右锚点在 OffsetX，Width 仅作向左换行上限），保持原版 Width 不缩防换行
		MODSetTextStyle( screen.RarityText, titleFS, true )
		if screen.RarityText then screen.RarityText.Width = origLayout.Text.RarityText.Width or 720 end
		if screen.CostText then screen.CostText.FontSize = titleFS end

		-- 描述：行高间距收紧一致，框宽给足（每行约 38~42 汉字）
		if screen.DescriptionText then
			screen.DescriptionText.OffsetY = -20
			screen.DescriptionText.Width = math.min( math.max( 620, ( screen.DescriptionText.Width or 921.5 ) * math.max( cardScale, 0.78 ) ), maxTextWidth )
			screen.DescriptionText.LineSpacingBottom = 2.5
		end
		MODSetTextStyle( screen.DescriptionText, descFS, true )
		if screen.DescriptionText then screen.DescriptionText.LineSpacingBottom = 2.5 end

		-- 数值左右两栏：字号与描述一致，行距固定 28px（大于 18.5px 行高，AppendToId 堆叠不压行）
		screen.LineHeight = 28
		for _, statKey in ipairs( { "StatLineLeft", "StatLineRight" } ) do
			local st = screen[ statKey ]
			if st then
				st.FontSize = descFS
				st.TextSymbolScale = 1.0
				st.LineSpacingBottom = 2.5
				if st.Width ~= nil then st.Width = math.min( st.Width * cardScale, maxTextWidth * 0.48 ) end
			end
		end
		if screen.StatLineLeft then screen.StatLineLeft.Width = math.max( 220, ( origLayout.Text.StatLineLeft.Width or 420 ) * cardScale ) end
		if screen.StatLineRight then screen.StatLineRight.Width = math.max( 240, ( origLayout.Text.StatLineRight.Width or 485 ) * cardScale ) end

		screen.IconOffsetX = screen.IconOffsetX * cardScale
		screen.IconOffsetY = screen.IconOffsetY * cardScale
		if screen.Icon then screen.Icon.Scale = screen.Icon.Scale * cardScale end
		if screen.Frame then screen.Frame.Scale = screen.Frame.Scale * cardScale end
		screen.PinOffsetX = screen.PinOffsetX * cardScale
		screen.PinOffsetY = screen.PinOffsetY * cardScale
		screen.QuestIconOffsetX = screen.QuestIconOffsetX * cardScale
		screen.QuestIconOffsetY = screen.QuestIconOffsetY * cardScale
		screen.ExchangeIconOffsetX = screen.ExchangeIconOffsetX * cardScale
		screen.ExchangeIconOffsetY = screen.ExchangeIconOffsetY * cardScale
		if screen.ExchangeSymbol then
			screen.ExchangeSymbol.OffsetX = screen.ExchangeSymbol.OffsetX * cardScale
			screen.ExchangeSymbol.OffsetY = screen.ExchangeSymbol.OffsetY * cardScale
			screen.ExchangeSymbol.Scale = screen.ExchangeSymbol.Scale * cardScale
		end
		if screen.ElementIcon then
			screen.ElementIcon.XShift = screen.ElementIcon.XShift * cardScale
			screen.ElementIcon.YShift = screen.ElementIcon.YShift * cardScale
			screen.ElementIcon.Scale = screen.ElementIcon.Scale * cardScale
		end
		screen.BonusIconOffsetX = screen.BonusIconOffsetX * cardScale
		screen.BonusIconOffsetY = screen.BonusIconOffsetY * cardScale
		screen.SpellDuoIconOffsetX = screen.SpellDuoIconOffsetX * cardScale
		screen.SpellDuoIconOffsetY = screen.SpellDuoIconOffsetY * cardScale
		screen.PoseidonDuoIconOffsetX = screen.PoseidonDuoIconOffsetX * cardScale
		screen.PoseidonDuoIconOffsetY = screen.PoseidonDuoIconOffsetY * cardScale
		screen.TooltipOffsetX = math.max( 420, screen.TooltipOffsetX * cardScale )
	end
	-- ===== MOD END =====

	local blockedIndexes = {}
	for i = 1, TableLength(upgradeOptions) do
		table.insert( blockedIndexes, i )
	end
	
	for i = 1, CalcNumLootChoices( lootData ) do
		RemoveRandomValue( blockedIndexes )
	end
	
	screen.BlockedIndexes = blockedIndexes

	-- Sort traits in the following order: Melee, Secondary, Rush, Range
	-- MOD: Fechar按 Slot 排序。否则Completar com bênçãos de outros deuses的祝福会被插到本神祝福中间，
	-- 破坏「本神 -> 其他常规神 -> NPC 神/NPC 强化 -> 升级选项”的补位顺序。
	--[[
	table.sort(upgradeOptions, function (x, y)
		local slotToInt = function( slot )
			if slot ~= nil then
				local slotType = slot.Slot

				if slotType == "Melee" then
					return 0
				elseif slotType == "Secondary" then
					return 1
				elseif slotType == "Ranged" then
					return 2
				elseif slotType == "Rush" then
					return 3
				elseif slotType == "Mana" then
					return 4
				end
			end
			return 99
		end
		return slotToInt(TraitData[x.ItemName]) < slotToInt(TraitData[y.ItemName])
	end)
	]]

	local firstUnityBoon = GameState.Flags.SeenUnityBoons
	local firstUnityBoonId = nil

	screen.UpgradeButtons = {}
	for itemIndex, itemData in ipairs( upgradeOptions ) do
		local button = CreateUpgradeChoiceButton( screen, lootData, itemIndex, itemData, args )

		if firstOption then
			TeleportCursor({ DestinationId = button.Id, ForceUseCheck = true, })
			firstOption = false
		end
		if not firstUnityBoon and TraitData[itemData.ItemName] and TraitData[itemData.ItemName].IsElementalTrait then
			firstUnityBoon = true
			firstUnityBoonId = button.Id
			GameState.Flags.SeenUnityBoons = true
		end
		table.insert( screen.UpgradeButtons, button )
		-- stagger button animations
		waitUnmodified( 0.06 )
	end
	
	if not GameState.Flags.SeenElementalIcons and IsGameStateEligible( screen, TraitRarityData.ElementalGameStateRequirements ) and ( lootData.GodLoot or lootData.TreatAsGodLootByShops) then
		waitUnmodified(0.2)
		for itemIndex, itemData in ipairs( upgradeOptions ) do
			local elementIconKey = "PurchaseButton"..itemIndex.."ElementIcon"
			if components[elementIconKey] ~= nil then
				thread( ElementalIconsUnlockedPresentation, components[elementIconKey].Id )
				wait(0.4)
			end
		end
		OpenElementalPromptScreen( screen )
		GameState.Flags.SeenElementalIcons = true
	end

	if firstUnityBoon then
		thread( FirstUnityBoonPresentation, firstUnityBoonId )
	end

	if HeroHasTrait( "PanelRerollMetaUpgrade" ) then
		local cost = -1
		if lootData.BlockReroll then
			cost = -1
		elseif lootData.Name == "WeaponUpgrade" then
			cost = RerollCosts.Hammer
		else
			cost = RerollCosts.Boon
		end
		local baseCost = cost

		local name = "Boon_Reroll"
		local tooltip = "MetaUpgradeRerollHint"
		if cost >= 0 then

			local increment = 0
			if CurrentRun.CurrentRoom.SpentRerolls then
				increment = CurrentRun.CurrentRoom.SpentRerolls[lootData.ObjectId] or 0
			end
			cost = cost + increment
		else
			name = "RerollPanel_Blocked"
			tooltip = "MetaUpgradeRerollBlockedHint"
		end
		local color = Color.White
		if CurrentRun.NumRerolls < cost or cost < 0 then
			color = Color.CostUnaffordable
		end
		components.RerollButton.Cost = cost
		if CurrentRun.NumRerolls < cost or cost < 0 then
			SetAlpha({ Id = screen.Components.RerollButton.Id, Fraction = 0.0, Duration = 0.2 })
		elseif baseCost > 0 then
			components.RerollButton.OnPressedFunctionName = "AttemptPanelReroll"
			components.RerollButton.RerollFunctionName = "RerollBoonLoot"
			components.RerollButton.RerollColor = lootData.LootColor
			components.RerollButton.RerollId = lootData.ObjectId
			components.RerollButton.LootData = lootData
			components.RerollButton.Cost = cost
			ModifyTextBox({ Id = components.RerollButton.Id, Text = name, LuaKey = "TempTextData", LuaValue = { Amount = cost }})

			SetAlpha({ Id = screen.Components.RerollButton.Id, Fraction = 1.0, Duration = 0.2 })
		else
			SetAlpha({ Id = screen.Components.RerollButton.Id, Fraction = 0.0, Duration = 0.2 })
		end
	end

	if screen.Components.BoonListButton ~= nil then
		if lootData.StackOnly then
			screen.Components.BoonListButton.OnPressedFunctionName = nil
		else
			SetAlpha({ Id = screen.Components.BoonListButton.Id, Fraction = 1.0, Duration = 0.2 })
		end
	end
end

function CreateUpgradeChoiceButton( screen, lootData, itemIndex, itemData, args )
	args = args or {}
	local components = screen.Components
	local upgradeName = lootData.Name
	local upgradeChoiceData = lootData
	-- MOD: 按实际选项数垂直居中（3 个时与原始位置完全一致；多选时卡片块略上移）
	-- MOD: 超过 7 个选项时左右两列排布，每列最多 MODRowsPerCol 行
	local modButtonCount = screen.MODButtonCount or GetTotalLootChoices()
	local modBlockOffsetY = screen.MODBlockOffsetY or 66
	local modColumnCount = screen.MODColumnCount or 1
	local modRowsPerCol = screen.MODRowsPerCol or modButtonCount
	local modIndex0 = itemIndex - 1
	local modCol = 0
	if modColumnCount > 1 then
		modCol = math.floor( modIndex0 / modRowsPerCol )
		if modCol > modColumnCount - 1 then modCol = modColumnCount - 1 end
	end
	local modRow = modIndex0 - modCol * modRowsPerCol
	local modRowsInCol = modRowsPerCol
	if modColumnCount > 1 then
		-- 最后一列可能不满（例如 9 选），该列按自己的行数垂直居中
		modRowsInCol = math.min( modRowsPerCol, modButtonCount - modCol * modRowsPerCol )
		if modRowsInCol < 1 then modRowsInCol = 1 end
	end
	local modColumnShiftX = 0
	if modColumnCount > 1 then
		modColumnShiftX = ( modCol - ( modColumnCount - 1 ) / 2 ) * ( screen.MODColumnSpacing or 0 )
	end
	local itemLocationY = ( ScreenCenterY + modBlockOffsetY ) - ( screen.ButtonSpacingY * ( modRowsInCol - 1 ) ) / 2 + screen.ButtonSpacingY * modRow
	local itemLocationX = ( screen.MODCenterX or ( ScreenCenterX - 355 ) ) + modColumnShiftX
	local blockedIndexes = screen.BlockedIndexes
	local upgradeData = nil
	local upgradeTitle = nil
	local upgradeDescription = nil
	local upgradeDescription2 = nil
	local tooltipData = nil
	local stackNum = 0
	upgradeData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.ItemName, Rarity = itemData.Rarity })
	-- MOD: 是否算「祝福”。IsGodTrait 默认只认 GodLoot=true，会漏掉 Hermes（GodLoot=false）
	-- 和 Artemis/Athena/Dionysus/Hades 等 NPC 神（只有 TreatAsGodLootByShops）；
	-- 这两类用 ForShop=true 再查一次。锤子、信物、Chaos 试炼不算祝福。
	local modItemTraitData = TraitData[ itemData.ItemName ]
	local modGodItem = itemData.MODForceGodStack
		or ( not itemData.MODIsUpgrade and modItemTraitData ~= nil and not modItemTraitData.IsHammerTrait
			and not ( TraitSetData and TraitSetData.Keepsakes and TraitSetData.Keepsakes[ itemData.ItemName ] )
			and ( IsGodTrait( itemData.ItemName ) or IsGodTrait( itemData.ItemName, { ForShop = true } ) ) )
	if not upgradeData.BlockStacking and modGodItem and not lootData.IgnoreStackBoost then
		if itemData.StackNum then
			stackNum = itemData.StackNum
		else
			local maxRank = GetTotalHeroTraitValue("MaxBonusBoonRankWeighted")
			local distribution = GetHeroTraitValues("MaxBonusBoonRankDistribution", { First = true })[1]
			if not IsEmpty( distribution ) and not IsEmpty(distribution[maxRank] ) then
				stackNum = GetRandomValueFromWeightedList( distribution[maxRank] )
			else
				stackNum = RandomInt( 0, maxRank )
			end
			if IsFateValid() and GetTotalHeroTraitValue("FatedBoonLevelBonus") > 0 then
				stackNum = stackNum + GetTotalHeroTraitValue("FatedBoonLevelBonus") + 1
			end
		end
		-- MOD: 祝福初次获取时，初始等级直接给到配置值（已拥有或不可堆叠的走原逻辑）
		local modFirstLevel = MODNum( "firstLevel50", 1 )
		if modFirstLevel ~= false then
			modFirstLevel = math.max( 1, math.floor( modFirstLevel ) )
		end
		if modFirstLevel ~= false and not HeroHasTrait( itemData.ItemName ) then
			stackNum = modFirstLevel
			if MODCapSpeedTraitLevel then
				stackNum = MODCapSpeedTraitLevel( itemData.ItemName, stackNum )
			end
		end
	end
	local traitNum = GetTraitCount(CurrentRun.Hero, { TraitData = upgradeData })
	if ( lootData.StackOnly or itemData.MODIsUpgrade ) and HeroHasTrait(itemData.ItemName) and not TraitData[itemData.ItemName].Hidden then
		upgradeTitle = "TraitLevel_Upgrade"
		upgradeData.Title = upgradeData.Name
	else
		upgradeTitle = GetTraitTooltipTitle( TraitData[itemData.ItemName] )
		upgradeData.Title = GetTraitTooltipTitle( TraitData[itemData.ItemName] )
	end

	if itemData.TraitToReplace ~= nil then
		upgradeData.TraitToReplace = itemData.TraitToReplace
		upgradeData.OldRarity = itemData.OldRarity
		local existingNum = GetTraitCount( CurrentRun.Hero, { Name = upgradeData.TraitToReplace } )
		local newNum = existingNum + GetTotalHeroTraitValue("ExchangeLevelBonus")
		tooltipData =  GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.ItemName, StackNum = newNum, RarityMultiplier = upgradeData.RarityMultiplier})
		if newNum > 1 then
			upgradeTitle = "TraitLevel_Exchange"
			tooltipData.Title = GetTraitTooltipTitle( TraitData[upgradeData.Name])
			tooltipData.Level = newNum
			upgradeData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.ItemName, StackNum = newNum, Rarity = itemData.Rarity, RarityMultiplier = upgradeData.RarityMultiplier})
			upgradeData.TraitToReplace = itemData.TraitToReplace
		end
		SetTraitTextData( tooltipData )
	elseif stackNum > 0 and not lootData.StackOnly and not itemData.MODIsUpgrade then
		tooltipData =  GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.ItemName, StackNum = stackNum, RarityMultiplier = upgradeData.RarityMultiplier})
		upgradeData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.ItemName, Rarity = itemData.Rarity, StackNum = stackNum })
		upgradeTitle = "TraitLevel_Exchange"
		tooltipData.Title = GetTraitTooltipTitle( TraitData[upgradeData.Name])
		tooltipData.Level = stackNum
		SetTraitTextData( tooltipData )
	elseif ( lootData.StackOnly or itemData.MODIsUpgrade ) and upgradeData.Name ~= "FallbackGold" then
		local modDefaultFill = MODNum( "upgradeFill", 1 )
		if modDefaultFill == false then
			modDefaultFill = 1
		end
		local modUpgradeAmount = itemData.MODIsUpgrade and ( itemData.MODStackNum or math.floor( modDefaultFill ) ) or lootData.StackNum
		tooltipData = GetHeroTrait( upgradeData.Name ) or upgradeData
		local startingStackNum = tooltipData.StackNum or 1
		if MODCapSpeedTraitUpgradeAmount then
			itemData.MODStackNum = MODCapSpeedTraitUpgradeAmount( itemData.ItemName, startingStackNum, modUpgradeAmount )
			modUpgradeAmount = itemData.MODStackNum
		end
		tooltipData.OldLevel = startingStackNum
		tooltipData.NewLevel = startingStackNum + modUpgradeAmount
		local stackTooltipData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.ItemName, StackNum = startingStackNum + modUpgradeAmount, RarityMultiplier = tooltipData.RarityMultiplier})
		SetTraitTextData( tooltipData, { ReplacementTraitData = stackTooltipData })
		itemData.Rarity = tooltipData.Rarity
		upgradeData.Rarity = tooltipData.Rarity
	elseif itemData.Type == "TransformingTrait" then
		local blessingData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.ItemName, Rarity = itemData.Rarity })
		local curseData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = itemData.SecondaryItemName, Rarity = itemData.Rarity })
		curseData.OnExpire = curseData.OnExpire or {}
		curseData.OnExpire.TraitData = blessingData
		
		curseData.TraitTitle = "ChaosCombo_"..curseData.Name.."_"..blessingData.Name
		--blessingData.Title = "ChaosBlessingFormat"

		SetTraitTextData( blessingData )
		SetTraitTextData( curseData )

		tooltipData = MergeTables( tooltipData, blessingData )
		tooltipData = MergeTables( tooltipData, curseData )
		tooltipData.Blessing = itemData.ItemName
		tooltipData.Curse = itemData.SecondaryItemName

		upgradeTitle = curseData.TraitTitle
		upgradeDescription = curseData.Name
		upgradeDescription2 = blessingData.Name
		upgradeData = DeepCopyTable( curseData )
		--upgradeData.Icon = blessingData.Icon
		upgradeData.ExtractData = upgradeData.ExtractData or {}
		local extractedData = GetExtractData( blessingData )
		for i, value in pairs(extractedData) do
			local key = value.ExtractAs
			if key then
				upgradeData.ExtractData[key] = blessingData[key]
			end
		end
	else
		if upgradeData.PrePickSacrificeBoon and upgradeData.SacrificedTraitName == nil then
			upgradeData.SacrificedTraitName = GetRandomSacrificeTraitData().Name
		end
		tooltipData = upgradeData
		SetTraitTextData( tooltipData )
	end

	if itemData.Type ~= "TransformingTrait" then
		upgradeDescription = GetTraitTooltip( tooltipData , { Default = upgradeData.Title })
	upgradeDescription = MODGluePunctuation( upgradeDescription )
	end

	if tooltipData.MergeTooltipDataFromSession then
		local newData = {}
		for key, sessionKey in pairs( tooltipData.MergeTooltipDataFromSession ) do
			-- MOD: 会话数据可能不存在（例如Completar com bênçãos de outros deuses塞进来的 Circe DoubleFamiliarTrait），
			-- 原版这里直接 SessionMapState[sessionKey].ExtractData 会索引 nil 崩溃。
			local sessionData = SessionMapState and SessionMapState[ sessionKey ]
			if sessionData and sessionData.ExtractData then
				newData[key] = sessionData
				upgradeData.StatLine = SessionMapState.StatLine
				upgradeData[key] = {}
				upgradeData[key].ExtractData = {}
				for extractAs, value in pairs( sessionData.ExtractData ) do
					upgradeData[key].ExtractData[extractAs] = value
				end
			end
		end
		tooltipData = MergeTables( tooltipData, newData ) 
	end

	-- Setting button graphic based on boon type
	local purchaseButtonKey = "PurchaseButton"..itemIndex

	local overlayLayer = "Combat_Menu_Overlay_Backing"

	local purchaseButton = ShallowCopyTable( screen.PurchaseButton )
	purchaseButton.X = itemLocationX + screen.ButtonOffsetX
	purchaseButton.Y = itemLocationY
	--DebugPrint({ Text = "upgradeData.Rarity = "..upgradeData.Rarity })
	local backingAnim = upgradeData.UpgradeChoiceBackingAnimation or screen.RarityBackingAnimations[upgradeData.Rarity]
	if backingAnim ~= nil then
		--DebugPrint({ Text = "backingAnim = "..backingAnim })
		purchaseButton.Animation = backingAnim
	end
	purchaseButton.Group = args.ButtonGroupName or purchaseButton.Group
	-- MOD: 多选时整张卡（含卡框图形）按同一比例等比缩小
	purchaseButton.Scale = ( purchaseButton.Scale or 1 ) * ( screen.MODCardScale or 1 )
	components[purchaseButtonKey] = CreateScreenComponent( purchaseButton )
	components[purchaseButtonKey].BackingAnim = backingAnim
	
	if itemData.SlotEntranceAnimation ~= nil then
		CreateAnimation({ Name = itemData.SlotEntranceAnimation, DestinationId = components[purchaseButtonKey].Id })
	elseif TraitData[upgradeData.Name] and TraitData[upgradeData.Name].FirstTimeEntranceAnimation and not GameState.TraitsSeen[upgradeData.Name] then
		CreateAnimation({ Name = TraitData[upgradeData.Name].FirstTimeEntranceAnimation, DestinationId = components[purchaseButtonKey].Id })
	elseif upgradeData.Rarity == "Legendary" or upgradeData.Rarity == "Duo" then
		if TraitData[upgradeData.Name].IsDuoBoon then
			CreateAnimation({ Name = "BoonEntranceDuo", DestinationId = components[purchaseButtonKey].Id })
		else
			CreateAnimation({ Name = "BoonEntranceLegendary", DestinationId = components[purchaseButtonKey].Id }) 
		end
	end

	GameState.TraitsSeen[upgradeData.Name] = true

	local highlight = ShallowCopyTable( screen.Highlight )
	highlight.X = purchaseButton.X
	highlight.Y = purchaseButton.Y
	if Contains( blockedIndexes, itemIndex ) then
		itemData.Blocked = true
		overlayLayer = "Combat_Menu"
		AddInteractBlock( components[purchaseButtonKey], "TraitLocked" )
		ModifyTextBox({ Id = components[purchaseButtonKey].Id, BlockTooltip = true })
		thread( TraitLockedPresentation, { Screen = screen, Components = components, HighlightKey = purchaseButtonKey.."Highlight", Id = purchaseButtonKey, OffsetX = highlight.X, OffsetY = highlight.Y, TooltipOffsetX = screen.TooltipOffsetX } )
	end
	highlight.Group = args.ButtonGroupName or highlight.Group
	highlight.Scale = ( highlight.Scale or 1 ) * ( screen.MODCardScale or 1 )
	components[purchaseButtonKey.."Highlight"] = CreateScreenComponent( highlight )

	if upgradeData.Icon ~= nil then
		local icon = ShallowCopyTable( screen.Icon )
		icon.X = screen.IconOffsetX + itemLocationX + screen.ButtonOffsetX
		icon.Y = screen.IconOffsetY + itemLocationY
		icon.Animation = upgradeData.Icon
		icon.Group = args.ButtonGroupName or icon.Group
		components[purchaseButtonKey.."Icon"] = CreateScreenComponent( icon )
	end

	components[purchaseButtonKey.."PinIcon"] = CreateScreenComponent({ Name = "BlankObstacle", Group = "Combat_Menu_Overlay", Animation = "StoreItemPin", Alpha = 0, X = screen.PinOffsetX + itemLocationX, Y = screen.PinOffsetY + itemLocationY })

	if upgradeData.TraitToReplace ~= nil then

		screen.TraitToReplaceName = upgradeData.TraitToReplace

		local exchangeSymbol = screen.ExchangeSymbol
		components[purchaseButtonKey.."ExchangeSymbol"] = CreateScreenComponent( exchangeSymbol )
		Attach({ Id = components[purchaseButtonKey.."ExchangeSymbol"].Id, DestinationId = components[purchaseButtonKey].Id, OffsetX = exchangeSymbol.OffsetX, OffsetY = exchangeSymbol.OffsetY })
		
		components[purchaseButtonKey.."ExchangeIcon"] = CreateScreenComponent({ Name = "BlankObstacle", Group = overlayLayer, Scale = screen.Icon.Scale * screen.ExchangeIconScale })
		Attach({ Id = components[purchaseButtonKey.."ExchangeIcon"].Id, DestinationId = components[purchaseButtonKey].Id, OffsetX = screen.ExchangeIconOffsetX, OffsetY = screen.ExchangeIconOffsetY })
		SetAnimation({ DestinationId = components[purchaseButtonKey.."ExchangeIcon"].Id, Name = TraitData[upgradeData.TraitToReplace].Icon })

		components[purchaseButtonKey.."ExchangeIconFrame"] = CreateScreenComponent({ Name = "BlankObstacle", Group = overlayLayer, Scale = screen.Icon.Scale * screen.ExchangeIconScale })		
		Attach({ Id = components[purchaseButtonKey.."ExchangeIconFrame"].Id, DestinationId = components[purchaseButtonKey].Id, OffsetX = screen.ExchangeIconOffsetX, OffsetY = screen.ExchangeIconOffsetY })
		SetAnimation({ DestinationId = components[purchaseButtonKey.."ExchangeIconFrame"].Id, Name = "BoonIcon_Frame_".. itemData.OldRarity })

		Flash({ Id = components[purchaseButtonKey.."ExchangeIcon"].Id, Speed = screen.ExchangeFlashSpeed, MinFraction = screen.ExchangeFlashMinFraction, MaxFraction = screen.ExchangeFlashMaxFraction, Color = screen.ExchangeFlashColor })
		Flash({ Id = components[purchaseButtonKey.."ExchangeIconFrame"].Id, Speed = screen.ExchangeFlashSpeed, MinFraction = screen.ExchangeFlashMinFraction, MaxFraction = screen.ExchangeFlashMaxFraction, Color = screen.ExchangeFlashColor })
		-- Flash({ Id = components[purchaseButtonKey.."ExchangeSymbol"].Id, Speed = screen.ExchangeFlashSpeed, MinFraction = screen.ExchangeFlashMinFraction, MaxFraction = screen.ExchangeFlashMaxFraction, Color = screen.ExchangeFlashColor })

		-- Hidden description for tooltip
		CreateTextBox({ Id = components[purchaseButtonKey].Id,
			Text = "WillReplace",
			Color = Color.Transparent,
			LuaKey = "PurchaseTraitData",
			LuaValue = upgradeData,
		})

	end

	local frame = ShallowCopyTable( screen.Frame )
	frame.X = screen.IconOffsetX + itemLocationX + screen.ButtonOffsetX
	frame.Y = screen.IconOffsetY + itemLocationY
	frame.Animation = GetTraitFrame( upgradeData )
	frame.Group = args.ButtonGroupName or frame.Group
	components[purchaseButtonKey.."Frame"] = CreateScreenComponent( frame )

	-- Button data setup
	local button = components[purchaseButtonKey]
	button.OnPressedFunctionName = "HandleUpgradeChoiceSelection"
	button.OnMouseOverFunctionName = "MouseOverBoonButton"
	button.OnMouseOffFunctionName = "MouseOffBoonButton"
	button.Data = upgradeData
	button.MODIsUpgrade = itemData.MODIsUpgrade
	button.MODStackNum = itemData.MODStackNum
	button.Screen = screen
	button.UpgradeName = upgradeName
	button.Type = itemData.Type
	button.LootData = lootData
	button.LootColor = upgradeChoiceData.LootColor
	button.BoonGetColor = upgradeChoiceData.BoonGetColor
	button.Highlight = components[purchaseButtonKey.."Highlight"]
	button.PinIcon = components[purchaseButtonKey.."PinIcon"]
	button.StackNum = stackNum
	button.Index = itemIndex

	if screen.Source and screen.Source.OnPressedFunctionNameOverride then
		button.OnPressedFunctionName = screen.Source.OnPressedFunctionNameOverride 
	end
	AttachLua({ Id = components[purchaseButtonKey].Id, Table = components[purchaseButtonKey] })
	components[components[purchaseButtonKey].Id] = purchaseButtonKey
	-- Creates upgrade slot text
	SetInteractProperty({ DestinationId = components[purchaseButtonKey].Id, Property = "TooltipOffsetX", Value = screen.TooltipOffsetX })
	local selectionString = "UpgradeChoiceMenu_PermanentItem"
	local selectionStringColor = Color.Black

	local traitData = TraitData[itemData.ItemName]
	if traitData.Slot ~= nil then
		selectionString = "UpgradeChoiceMenu_"..traitData.Slot
	end

	local rarity = itemData.Rarity
	if not rarity then
		rarity = "Common"
	end
	local text = "Boon_"..rarity
	local overlayLayer = ""
	if upgradeData.CustomRarityName then
		text = upgradeData.CustomRarityName
	end
	local color = Color["BoonPatch" .. rarity]
	if upgradeData.CustomRarityColor then
		color = upgradeData.CustomRarityColor
	end

	local rarityText = ShallowCopyTable( screen.RarityText )
	rarityText.Id = button.Id
	rarityText.Text = text
	rarityText.Color = color
	CreateTextBox( rarityText )

	local titleText = ShallowCopyTable( screen.TitleText )
	titleText.Id = button.Id
	titleText.Text = upgradeTitle
	titleText.Color = color
	titleText.LuaValue = tooltipData
	CreateTextBox( titleText )

	local descriptionText = ShallowCopyTable( screen.DescriptionText )
	descriptionText.Id = button.Id
	descriptionText.Text = upgradeDescription
	descriptionText.LuaValue = tooltipData
	descriptionText.TextSymbolScale = upgradeData.DescriptionTextSymbolScale or descriptionText.TextSymbolScale
	-- MOD: 符号最终像素 = 字号 × 符号缩放，引擎要求 >=13px。按当前字号反推符号缩放下限，
	-- 无论是否缩放、无论祝福自带多小的符号缩放（如 0.6/0.67），都不跌破断言线。
	descriptionText.TextSymbolScale = math.max( descriptionText.TextSymbolScale or 0.8, 17.6 / ( descriptionText.FontSize or 19.5 ) )
	CreateTextBoxWithFormat( descriptionText )

	if upgradeDescription2 then
		local descriptionText2 = DeepCopyTable( screen.DescriptionText )
		descriptionText2.Id = button.Id
		descriptionText2.Text = MODGluePunctuation( upgradeDescription2 )
		descriptionText2.LuaValue = tooltipData
		descriptionText2.OffsetY = 0
		descriptionText2.LangOffsetY = nil
		descriptionText2.AppendToId = descriptionText.Id
		descriptionText2.TextSymbolScale = math.max( descriptionText2.TextSymbolScale or 0.8, 17.6 / ( descriptionText2.FontSize or 19.5 ) )
		CreateTextBoxWithFormat( descriptionText2 )
	end

	local statLines = traitData.StatLines
	if traitData.CustomStatLinesWithShrineUpgrade ~= nil and GetNumShrineUpgrades( traitData.CustomStatLinesWithShrineUpgrade.ShrineUpgradeName ) > 0 then
		statLines = traitData.CustomStatLinesWithShrineUpgrade.StatLines
	end
	if traitData.DreamRunStatLines ~= nil and CurrentRun and CurrentRun.IsDreamRun then
		statLines = traitData.DreamRunStatLines
	end
	if statLines ~= nil then
		local appendToId = descriptionText.Id
		for lineNum, statLine in ipairs( statLines ) do
			if statLine ~= "" then

				local offsetY = (lineNum - 1) * screen.LineHeight

				local statLineLeft = ShallowCopyTable( screen.StatLineLeft )
				statLineLeft.Id = button.Id
				statLineLeft.Text = MODGluePunctuation( statLine )
				statLineLeft.OffsetY = offsetY
				statLineLeft.AppendToId = appendToId
				statLineLeft.LuaValue = tooltipData
				statLineLeft.TextSymbolScale = math.max( statLineLeft.TextSymbolScale or 0.8, 17.6 / ( statLineLeft.FontSize or 19.5 ) )
				CreateTextBoxWithFormat( statLineLeft )

				local statLineRight = ShallowCopyTable( screen.StatLineRight )
				statLineRight.Id = button.Id
				statLineRight.Text = MODGluePunctuation( statLine )
				statLineRight.OffsetY = offsetY
				statLineRight.AppendToId = appendToId
				statLineRight.LuaValue = tooltipData
				statLineRight.TextSymbolScale = math.max( statLineRight.TextSymbolScale or 0.8, 17.6 / ( statLineRight.FontSize or 19.5 ) )
				CreateTextBoxWithFormat( statLineRight )

			end
		end
	end

	-- MOD: 超过 3 选时隐藏 lore 引言，省出纵向空间给描述/数值，避免卡间压字
	if traitData.FlavorText ~= nil and ( screen.MODButtonCount or 0 ) <= 3 then
		local flavorText = ShallowCopyTable( screen.FlavorText )
		flavorText.Id = button.Id
		flavorText.Text = MODGluePunctuation( traitData.FlavorText )
		-- MOD: 引言字号 18 且原版不带符号缩放，引擎默认符号缩放(0.65/0.7)会把它压到 11.7/12.6px 踩断言。
		-- 显式给符号缩放并按字号反推下限，保证 >=13px。
		flavorText.TextSymbolScale = math.max( flavorText.TextSymbolScale or 0.8, 17.6 / ( flavorText.FontSize or 18 ) )
		CreateTextBox( flavorText )
	end

	local needsQuestIcon = false
	if not GameState.TraitsTaken[upgradeData.Name] and HasActiveQuestForName( upgradeData.Name ) then
		needsQuestIcon = true
	elseif itemData.ItemName ~= nil and not GameState.TraitsTaken[itemData.ItemName] and HasActiveQuestForName( itemData.ItemName ) then
		needsQuestIcon = true
	end

	if needsQuestIcon then
		components[purchaseButtonKey.."QuestIcon"] = CreateScreenComponent({ Name = "BlankObstacle", Group = args.ButtonGroupName or "Combat_Menu", X = itemLocationX + screen.QuestIconOffsetX, Y = itemLocationY + screen.QuestIconOffsetY })
		SetAnimation({ DestinationId = components[purchaseButtonKey.."QuestIcon"].Id, Name = "QuestItemFound" })
		-- Silent toolip
		CreateTextBox({ Id = components[purchaseButtonKey].Id, TextSymbolScale = 0, Text = "TraitQuestItem", Color = Color.Transparent, LuaKey = "TooltipData", LuaValue = tooltipData, })
	end

	if not lootData.StackOnly and not itemData.MODIsUpgrade and IsBoonRequiredForPins( upgradeData.Name ) then
		SetAlpha({ Id = components[purchaseButtonKey.."PinIcon"].Id, Fraction = 1 })
		-- Silent toolip
		local tooltipText = "NeededPinBoonTooltip"
		if IsBoonPinned( upgradeData.Name) then
			tooltipText = "NeededPinBoonTooltip_Pinned"
		end
		CreateTextBox({ Id = components[purchaseButtonKey].Id, TextSymbolScale = 0, Text = tooltipText, Color = Color.Transparent })
	end

	if tooltipData.AddLuckTooltip then
		CreateTextBox({
			Text = "BoostedLuck_Tooltip",
			Id = components[purchaseButtonKey].Id,
			UseDescription = true,
			TextSymbolScale = 0,
			Color = Color.Transparent,
		})
	end

	if tooltipData.AddSpeedTooltip then
		CreateTextBox({
			Text = "BoostedSpeed_Tooltip",
			Id = components[purchaseButtonKey].Id,
			UseDescription = true,
			TextSymbolScale = 0,
			Color = Color.Transparent,
		})
	end

	if not IsEmpty( upgradeData.Elements ) then
		local elementName = GetFirstValue( upgradeData.Elements )
		local elementIcon = screen.ElementIcon
		elementIcon.Name = TraitElementData[elementName].Icon
		elementIcon.X = itemLocationX + elementIcon.XShift
		elementIcon.Y = itemLocationY + elementIcon.YShift
		components[purchaseButtonKey.."ElementIcon"] = CreateScreenComponent( elementIcon )
		if not GameState.Flags.SeenElementalIcons then
			SetAlpha({ Id = components[purchaseButtonKey.."ElementIcon"].Id, Fraction = 0, Duration = 0 })
		end
	end
	return components[purchaseButtonKey]
end

function DestroyBoonLootButtons( screen, lootData )
	for index = 1, GetTotalLootChoices() do
		DestroyBoonLootButton( screen, index )
	end
end

function DestroyBoonLootButton( screen, index )
	local components = screen.Components
	local toDestroy = {}
	local destroyIndexes = {
	"PurchaseButton"..index,
	"PurchaseButton"..index.. "Lock",
	"PurchaseButton"..index.. "Highlight",
	"PurchaseButton"..index.. "Icon",
	"PurchaseButton"..index.. "ExchangeIcon",
	"PurchaseButton"..index.. "ExchangeIconFrame",
	"PurchaseButton"..index.. "QuestIcon",
	"PurchaseButton"..index.. "PinIcon",
	"PurchaseButton"..index.. "ElementIcon",
	"Backing"..index,
	"PurchaseButton"..index.. "Frame",
	"PurchaseButton"..index.. "Patch",
	}
	for i, indexName in pairs( destroyIndexes ) do
		if components[indexName] then
			table.insert(toDestroy, components[indexName].Id)
			components[indexName] = nil
		end
	end
	Destroy({ Ids = toDestroy })
end

function RerollBoonLoot( screen, button )	
	local lootData = button.LootData
	DestroyBoonLootButtons( screen, lootData )
	local itemNames = {}
	for i, value in pairs( lootData.UpgradeOptions ) do
		table.insert( itemNames, value.ItemName )
	end
	SetTraitsOnLoot( lootData, { BoonRaritiesOverride = lootData.RarityChances, IgnoreAllRarityBonus = true, IgnoreRoomRarityBonus = true, ExclusionNames = { GetRandomValue( itemNames )}})
	
	ModifyTextBox({ Id = screen.Components.RerollIcon.Id, Text = CurrentRun.NumRerolls, AutoSetDataProperties = false, })
	CreateBoonLootButtons( screen, lootData, true )
end

function GetRarityValue( rarity )
	local rarityOrdering = TraitRarityData.RarityValues
	return rarityOrdering[rarity] or 1
end

function GetRarityKey( index, customTable )
	local rarityTable = customTable or TraitRarityData.RarityUpgradeOrder
	return rarityTable[index]
end

function GetUpgradedRarity( baseRarity, rarityUpgradeOrder )
	local rarityTable = rarityUpgradeOrder or TraitRarityData.RarityUpgradeOrder
	baseRarity = baseRarity or "Common"
	local key = GetKey( rarityTable, baseRarity )
	if key and rarityTable[key + 1] then
		return rarityTable[key + 1]
	end
end

function GetPriorityTraits( traitNames, lootData, args )
	if traitNames == nil then
		return {}
	end
	args = args or {}

	local priorityOptions = {}
	local heroHasPriorityTrait = false
	local occupiedSlots = {}
	local guaranteedSlots = {"Melee", "Secondary"} 
	local traitsWithGuaranteedSlot = {}

	for i, traitData in ipairs( CurrentRun.Hero.Traits ) do
		if traitData.Slot then
			occupiedSlots[traitData.Slot] = true
		end
	end

	for index, traitName in ipairs(traitNames) do

		if TraitData[traitName] and (lootData.StripRequirements or IsTraitEligible( TraitData[traitName] )) then
			if not HeroHasTrait(traitName) and not occupiedSlots[TraitData[traitName].Slot] then
				local data = { ItemName = traitName, Type = "Trait"}
				table.insert(priorityOptions, data)
				if Contains(guaranteedSlots, TraitData[traitName].Slot) then
					table.insert(traitsWithGuaranteedSlot, traitName)
				end
			else
				heroHasPriorityTrait = true
			end
		end
	end

	if heroHasPriorityTrait then
		return { GetRandomValue(priorityOptions) }
	end
	while TableLength( priorityOptions ) > GetTotalLootChoices() do
		RemoveRandomValue( priorityOptions )
		priorityOptions = CollapseTable( priorityOptions )
	end
	local hasGuarantee = false
	if IsEmpty(traitsWithGuaranteedSlot)  then
		hasGuarantee = true
	end
	
	for i, option in pairs(priorityOptions) do
		if Contains(guaranteedSlots, TraitData[option.ItemName].Slot) then
			hasGuarantee = true
		end
	end
	if not hasGuarantee then
		priorityOptions[1].ItemName = GetRandomValue( traitsWithGuaranteedSlot )
	end
	return priorityOptions
end

function GetReplacementTraits( traitNames, onlyFromLootName )
	if traitNames == nil then
		return {}
	end

	local priorityOptions = {}
	local occupiedSlots = {}

	for i, traitData in ipairs( CurrentRun.Hero.Traits ) do
		if traitData.Slot then
			if not occupiedSlots[traitData.Slot] then
				occupiedSlots[traitData.Slot] = { TraitName = traitData.Name, Rarity = "Common" }
			end
			if  traitData.Rarity ~= nil and GetRarityValue( traitData.Rarity ) > GetRarityValue( occupiedSlots[traitData.Slot].Rarity ) then
				occupiedSlots[traitData.Slot].Rarity = traitData.Rarity
			end
		end
	end

	for index, traitName in ipairs(traitNames) do
		local slot = TraitData[traitName].Slot
		if IsTraitEligible( TraitData[traitName] ) and not HeroHasTrait(traitName) and occupiedSlots[slot] and GetUpgradedRarity(occupiedSlots[slot].Rarity) ~= nil and ( onlyFromLootName == nil or LootData[onlyFromLootName].TraitIndex[occupiedSlots[slot].TraitName] ) then
			local data = { ItemName = traitName, Type = "Trait", TraitToReplace = occupiedSlots[slot].TraitName, OldRarity = occupiedSlots[slot].Rarity, Rarity = GetUpgradedRarity(occupiedSlots[slot].Rarity) }
			table.insert(priorityOptions, data)
		end
	end
	return { GetRandomValue(priorityOptions) }
end

function GetEligibleWeaponTraits( traitNames )
	if not traitNames then 
		return 
	end
	local ineligibleTraits = {}

	for i, traitData in ipairs( CurrentRun.Hero.Traits ) do
		local traitSlot = traitData.Slot
		if traitSlot  ~= nil then
			-- If the traits overlap type and aren't the same name then that slot is taken
			for s, possibleTraitName in pairs( traitNames ) do
				local possibleTraitData = TraitData[possibleTraitName]
				if possibleTraitData ~= nil and traitSlot == possibleTraitData.Slot then
					table.insert(ineligibleTraits, possibleTraitName)
				end
			end
		end
	end

	local eligibleTraits = {}
	if traitNames ~= nil then
	for i, traitName in pairs(traitNames) do
		if not Contains(ineligibleTraits, traitName) then
			table.insert(eligibleTraits, traitName)
		end
	end
	end

	return eligibleTraits
end

function GetPriorityDependentTraits ( lootData )
	if not lootData.Traits then	
		return
	end

	local linkedTraits = {}
	local orderedLinkedUpgrades = CollapseTableAsOrderedKeyValuePairs( lootData.Traits )
	for i, kvp in ipairs( orderedLinkedUpgrades ) do
		local traitName = kvp.Value

		local dependencyTable = TraitRequirements[traitName]
		local valid = false
		if dependencyTable and not HeroHasTrait( traitName ) and ( IsTraitEligible( TraitData[traitName] ) or lootData.StripRequirements ) then
			valid = HasTraitRequirements( traitName )

			if valid and dependencyTable.PriorityChance ~= nil then
				table.insert( linkedTraits, { TraitName = traitName, PriorityChance = dependencyTable.PriorityChance })
			end
		end
	end

	return linkedTraits
end
function GetEligibleTraitUpgrades ( lootData )
	local eligibleTraits = {}
	local linkedTraits = {}
	local orderedUpgrades = CollapseTableAsOrderedKeyValuePairs( lootData.Traits )
	for i, kvp in ipairs( orderedUpgrades) do
		local traitName = kvp.Value
		local valid = false
		if not TraitRequirements[traitName] then
			valid = true
		elseif IsTraitEligible( TraitData[traitName] ) or lootData.StripRequirements then
			valid = HasTraitRequirements( traitName )
		end

		if valid then
			table.insert( linkedTraits, traitName )
		end
	end

	return CombineTablesIPairs(eligibleTraits, linkedTraits )
end

function GetEligibleUpgrades( upgradeOptions, lootData, upgradeChoiceData )
	local eligibleUpgrades = {}

	if lootData.StackOnly then
		local upgradeableGodTraitsKVPs = CollapseTableAsOrderedKeyValuePairs(GetAllUpgradeableGodTraits( lootData.StackNum ))
		for i, kvp in ipairs( upgradeableGodTraitsKVPs ) do
			local traitName = kvp.Key
			table.insert(eligibleUpgrades, { ItemName = traitName, Type = "Trait"})
		end
	else
		if upgradeChoiceData.WeaponUpgrades then 
			local eligibleWeaponUpgrades = GetEligibleWeaponTraits(upgradeChoiceData.WeaponUpgrades)
			for i, traitName in pairs(eligibleWeaponUpgrades) do
				table.insert(eligibleUpgrades, { ItemName = traitName, Type = "Trait"})
			end
		end

		local eligibleTraitUpgrades = GetEligibleTraitUpgrades(upgradeChoiceData) or {}

		for i, traitName in ipairs(eligibleTraitUpgrades) do
			table.insert(eligibleUpgrades, { ItemName = traitName, Type = "Trait"})
		end
	end

	local toRemove = {}
	for i, upgradeData in ipairs(eligibleUpgrades) do
		local traitData = TraitData[upgradeData.ItemName]
		if not lootData.StackOnly and HeroHasTrait(upgradeData.ItemName) then
			table.insert(toRemove, upgradeData)
		elseif not lootData.StripRequirements and not IsTraitEligible( traitData, { AllowBannedTraits = lootData.StackOnly } ) then
			table.insert(toRemove, upgradeData)
		end
	end

	for i, value in ipairs(toRemove) do
		RemoveValue(eligibleUpgrades, value )
	end
	eligibleUpgrades = CollapseTableOrdered(eligibleUpgrades)
	return eligibleUpgrades
end

-- MOD: 三重祝福的即时反馈（Todos非阻塞：音效 + 英雄金光 + 浮字，不等任何动画）
function MODFastDoubleBoonFx()
	PlaySound({ Name = "/SFX/Menu Sounds/PortraitEmoteSparklySFX" })
	CreateAnimation({ Name = "BiomeStateGoldFx", DestinationId = CurrentRun.Hero.ObjectId, Group = "Combat_Menu_Additive" })
	thread( InCombatTextArgs, { TargetId = CurrentRun.Hero.ObjectId, Text = "DoubleBoonSuccess", ScreenSpace = true, SkipRise = true, PreDelay = 0.0, Duration = 0.6, OffsetX = 0, OffsetY = 0, Group = "Combat_Menu_Additive", Justification = "Center", FontSize = 30 } )
end

-- ============================================================================
-- MOD: 攻速广播类祝福的等级上限（防止 99 级把武器蓄力时间压成 0/负数）
--   数据里带 `SpeedPropertyChanges = true`（如赫米斯 HermesWeaponBoon/HermesSpecialBoon）
--   或 `WeaponSpeedMultiplier` 的祝福，引擎会按等级把倍率乘到武器的 ChargeTime 上，
--   等级越高减得越狠（实测 99 级时 WeaponLob 蓄力 0.23 被乘成 -2.08，倍率约 -9）。
--   骷髅 WeaponLob 没有普通冷却（Cooldown=0），蓄力时间失效后按攻击键就会触发
--   "Weapon has no rate-limit" 断言崩溃。实测每级约加深 0.1，5 级时倍率仍约 0.5，
--   既保留成倍攻速又绝不会变负数。这里在「显示”和「实际授予”两处同时封顶。
MOD_SPEED_TRAIT_MAX_LEVEL = 5

function MODTraitHasSpeedBroadcast( traitName )
	local traitData = TraitData[ traitName ]
	if traitData == nil then
		return false
	end
	if traitData.WeaponSpeedMultiplier ~= nil then
		return true
	end
	if traitData.PropertyChanges ~= nil then
		for _, change in pairs( traitData.PropertyChanges ) do
			if type( change ) == "table" and ( change.SpeedPropertyChanges == true or change.WeaponSpeedMultiplier ~= nil ) then
				return true
			end
		end
	end
	return false
end

function MODCapSpeedTraitLevel( traitName, level )
	if type( level ) ~= "number" or level <= MOD_SPEED_TRAIT_MAX_LEVEL then
		return level
	end
	if not MODTraitHasSpeedBroadcast( traitName ) then
		return level
	end
	return MOD_SPEED_TRAIT_MAX_LEVEL
end

-- 已拥有祝福升级时的增量封顶：返回还能升级的级数（0 = 已达上限不再升）
function MODCapSpeedTraitUpgradeAmount( traitName, currentLevel, amount )
	if type( amount ) ~= "number" or amount <= 0 then
		return amount
	end
	if not MODTraitHasSpeedBroadcast( traitName ) then
		return amount
	end
	currentLevel = currentLevel or 1
	local room = MOD_SPEED_TRAIT_MAX_LEVEL - currentLevel
	if room <= 0 then
		return 0
	end
	if amount > room then
		return room
	end
	return amount
end

-- 静默授予一个锤子选项（不播放选卡特效/过场，用于「锤子选1得Todos”的其余选项）
function MODGrantHammerQuiet( screen, button )
	local upgradeData = button.Data
	if upgradeData == nil or upgradeData.Name == nil then
		return nil
	end
	MODEnsureTraitLootLoaded( upgradeData.Name, true )
	local newTrait = AddTraitToHero({ TraitData = upgradeData, PreProcessedForDisplay = true, FromLoot = true })
	CurrentRun.PickedTraits[upgradeData.Name] = true
	IncrementTableValue( GameState.LootPickups, button.UpgradeName or upgradeData.Name )
	if MODWeaponRateLimitHeal then
		pcall( MODWeaponRateLimitHeal )
	end
	return newTrait
end

-- MOD: 静默授予一张祝福卡（「选1得N个”的其余卡用）：不播选卡动画/音效，
-- 避免一次同时播放多张的获取特效触发引擎 DrawableExts 预算断言。
-- 等级逻辑与玩家亲手点的那张完全一致。
function MODGrantBoonQuiet( screen, button )
	local upgradeData = button.Data
	if upgradeData == nil or upgradeData.Name == nil then
		return nil
	end
	-- 换神卡 / 升级再选卡依赖完整界面流程，静默处理会丢状态，跳过
	if upgradeData.TraitToReplace or button.LootData.UpgradeOnPick then
		return nil
	end
	-- 补位卡可能属于不在场的神：授予时原版会播该神语音，先补载其资源/语音包
	MODEnsureTraitLootLoaded( upgradeData.Name, true )
	if ( button.LootData.StackOnly or button.MODIsUpgrade ) and upgradeData.Name ~= "FallbackGold" then
		local modDefaultFill = MODNum( "upgradeFill", 1 )
		if modDefaultFill == false then
			modDefaultFill = 1
		end
		local modUpgradeAmount = button.LootData.StackOnly and button.LootData.StackNum or ( button.MODStackNum or math.floor( modDefaultFill ) )
		local modTraitDict = CurrentRun.Hero.TraitDictionary[upgradeData.Name]
		local traitData = modTraitDict and modTraitDict[1]
		if traitData then
			if MODCapSpeedTraitUpgradeAmount then
				modUpgradeAmount = MODCapSpeedTraitUpgradeAmount( upgradeData.Name, traitData.StackNum, modUpgradeAmount )
			end
			if modUpgradeAmount > 0 then
				IncreaseTraitLevel( traitData, modUpgradeAmount )
			end
		end
	else
		local baseTraitData = TraitData[upgradeData.Name]
		local modFirstLevel = MODNum( "firstLevel50", 1 )
		if modFirstLevel ~= false then
			modFirstLevel = math.max( 1, math.floor( modFirstLevel ) )
			if MODCapSpeedTraitLevel then
				modFirstLevel = MODCapSpeedTraitLevel( upgradeData.Name, modFirstLevel )
			end
			if baseTraitData ~= nil and not baseTraitData.BlockStacking and not baseTraitData.IsDuoBoon
				and not baseTraitData.IsHammerTrait
				and not ( TraitSetData and TraitSetData.Keepsakes and TraitSetData.Keepsakes[ upgradeData.Name ] )
				and not HeroHasTrait( upgradeData.Name )
				and ( upgradeData.StackNum or 1 ) < modFirstLevel then
				upgradeData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = upgradeData.Name, Rarity = upgradeData.Rarity, StackNum = modFirstLevel, RarityMultiplier = upgradeData.RarityMultiplier })
			end
		end
		AddTraitToHero({ TraitData = upgradeData, PreProcessedForDisplay = true, FromLoot = true })
	end
	CurrentRun.PickedTraits[upgradeData.Name] = true
	IncrementTableValue( GameState.LootPickups, button.UpgradeName or upgradeData.Name )
	if MODWeaponRateLimitHeal then
		pcall( MODWeaponRateLimitHeal )
	end
	return upgradeData
end

function HandleUpgradeChoiceSelection( screen, button, args )
	local buttonId = button.Id
	local upgradeData = button.Data
	local currentRun = CurrentRun
	args = args or {}

	screen.ChoiceMade = true
	
	currentRun.CurrentRoom.ReplacedTraitSource = nil

	-- MOD: 补位卡可能属于不在场的神，选中时原版会播该神语音；先补载其资源/语音包，
	-- 否则语音银行未加载会触发 "Bank not loaded for sound" 断言弹窗
	if upgradeData ~= nil and upgradeData.Name ~= nil then
		MODEnsureTraitLootLoaded( upgradeData.Name, true )
	end

	-- handle trait
	local newTrait = nil
	if upgradeData.TraitToReplace then
		RemoveWeaponTrait( upgradeData.TraitToReplace )
		newTrait = AddTraitToHero({ TraitData = upgradeData, FromLoot = true })
		currentRun.CurrentRoom.ReplacedTraitSource = GetLootSourceName(upgradeData.TraitToReplace)
		IncrementTableValue(CurrentRun, "SacrificeTraitCount" )
	else
		if ( button.LootData.StackOnly or button.MODIsUpgrade ) and upgradeData.Name ~= "FallbackGold" then
			local modDefaultFill = MODNum( "upgradeFill", 1 )
			if modDefaultFill == false then
				modDefaultFill = 1
			end
			local modUpgradeAmount = button.LootData.StackOnly and button.LootData.StackNum or ( button.MODStackNum or math.floor( modDefaultFill ) )
			local modTraitDict = CurrentRun.Hero.TraitDictionary[upgradeData.Name]
			local traitData = modTraitDict and modTraitDict[1]
			if traitData then
				if MODCapSpeedTraitUpgradeAmount then
					modUpgradeAmount = MODCapSpeedTraitUpgradeAmount( upgradeData.Name, traitData.StackNum, modUpgradeAmount )
				end
				if modUpgradeAmount > 0 then
					IncreaseTraitLevel( traitData, modUpgradeAmount )
				end
			end
		else
			-- MOD: 兜底——初次获得的普通祝福强制到配置等级（防止某些来源的卡片没带上初始等级）
			local baseTraitData = TraitData[upgradeData.Name]
			local modFirstLevel = MODNum( "firstLevel50", 1 )
			if modFirstLevel ~= false then
				modFirstLevel = math.max( 1, math.floor( modFirstLevel ) )
				if MODCapSpeedTraitLevel then
					modFirstLevel = MODCapSpeedTraitLevel( upgradeData.Name, modFirstLevel )
				end
				if baseTraitData ~= nil and not baseTraitData.BlockStacking and not baseTraitData.IsDuoBoon
					and not baseTraitData.IsHammerTrait
					and not ( TraitSetData and TraitSetData.Keepsakes and TraitSetData.Keepsakes[ upgradeData.Name ] )
					and not HeroHasTrait( upgradeData.Name ) and not button.LootData.StackOnly and not button.MODIsUpgrade
					and not upgradeData.TraitToReplace and ( upgradeData.StackNum or 1 ) < modFirstLevel then
					upgradeData = GetProcessedTraitData({ Unit = CurrentRun.Hero, TraitName = upgradeData.Name, Rarity = upgradeData.Rarity, StackNum = modFirstLevel, RarityMultiplier = upgradeData.RarityMultiplier })
				end
			end
			if button.LootData.UpgradeOnPick then
				local newButton = TryUpgradeBoon( button.LootData, screen, button )
				if newButton then
					upgradeData = newButton.Data
					waitUnmodified(0.8)
				end
			end
			newTrait = AddTraitToHero({ TraitData = upgradeData, PreProcessedForDisplay = true, FromLoot = true })
		end
	end
	-- 99 级攻速类祝福会把武器 ChargeTime 乘成 0/负数，获赠后立即自愈，防止下一次攻击触发限速断言
	if MODWeaponRateLimitHeal then
		pcall( MODWeaponRateLimitHeal )
	end
	if button.LootData.BanUnpickedBoonsEligible and not args.DoubleBoonChance then
		local numBans = MetaUpgradeData.BanUnpickedBoonsShrineUpgrade.ChangeValue
		if numBans >= 1 then
			local banCount = 0
			for index, otherUpgradeButton in ipairs( screen.UpgradeButtons ) do
				if otherUpgradeButton.Data.Name ~= upgradeData.Name then
					CurrentRun.BannedTraits[otherUpgradeButton.Data.Name] = true
					thread( BanUnpickedBoonPresentation, screen, otherUpgradeButton )
					banCount = banCount + 1
					if banCount >= numBans then
						break
					end
				end
			end
		end
	end
	if not args.DoubleBoonChance then
		LogUpgradeChoice( button )
	end
	CurrentRun.PickedTraits[upgradeData.Name] = true
	SessionMapState.LastUpgradeChoice = upgradeData.Name
	PlaySound({ Name = button.LootData.UpgradeSelectedSound or "/SFX/HeatRewardDrop", Id = buttonId })
	SetAlpha({ Id = buttonId, Fraction = 0 })
	
	CreateAnimation({ Name = "BoonGetBlack", DestinationId = buttonId, Scale = 1.0, Group = screen.ButtonGroupName or "Combat_Menu" })
	CreateAnimation({ Name = "BoonGet", DestinationId = buttonId, Scale = 1.0, Group = screen.PurchaseAnimationGroupName or "Combat_Menu_Additive", Color = button.BoonGetColor or button.LootColor })

	--wait( 0.4, RoomThreadName )
	local doubleBoonTrait = HasHeroTraitValue("DoubleBoonChance")
	local modPickCount = MODNum( "pickAll", 1 )
	local modPickAll = ( modPickCount ~= false )
	if modPickAll then
		-- MOD: 强制每次祝福必得 N 个。玩家点的那张走完整流程；其余卡用静默授予，
		-- 不再逐张递归（逐张递归会同时播放多张获取特效，触发引擎 DrawableExts 预算断言）。
		modPickCount = math.max( 1, math.floor( modPickCount ) )
		local modExtraRemaining = modPickCount - 1
		if ( button.LootData.GodLoot or button.LootData.TreatAsGodLootByShops) and not button.LootData.BlockDoubleBoon and modExtraRemaining > 0 then
			screen.MODPickedButtons = screen.MODPickedButtons or {}
			screen.MODPickedButtons[button] = true
			local validOtherChoices = {} 
			for i, lootbutton in pairs( screen.UpgradeButtons ) do
				if lootbutton ~= button and not screen.MODPickedButtons[lootbutton] and not lootbutton.Data.TraitToReplace and not lootbutton.Data.Blocked then
					table.insert( validOtherChoices, lootbutton )
				end
			end
			-- 按界面卡片顺序（已应用未获取优先/双重优先/心愿插队）依次选取，不再随机乱抽
			table.sort( validOtherChoices, function( a, b ) return ( a.Index or 0 ) < ( b.Index or 0 ) end )
			DestroyBoonLootButton( screen, button.Index )
			local modGranted = 0
			while modGranted < modExtraRemaining and not IsEmpty( validOtherChoices ) do
				local nextButton = table.remove( validOtherChoices, 1 )
				screen.MODPickedButtons[nextButton] = true
				local modOk, modResult = pcall( MODGrantBoonQuiet, screen, nextButton )
				if modOk and modResult ~= nil then
					modGranted = modGranted + 1
				elseif not modOk then
				end
			end
		elseif button.LootData.Name == "WeaponUpgrade" and modExtraRemaining > 0 then
			-- 锤子界面同样按「选1得N”生效（设大如 20 即一次拿Todos锤子）
			screen.MODPickedButtons = screen.MODPickedButtons or {}
			screen.MODPickedButtons[button] = true
			local modHammerChoices = {}
			for i, lootbutton in pairs( screen.UpgradeButtons ) do
				if lootbutton ~= button and not screen.MODPickedButtons[lootbutton] and not lootbutton.Data.Blocked then
					table.insert( modHammerChoices, lootbutton )
				end
			end
			table.sort( modHammerChoices, function( a, b ) return ( a.Index or 0 ) < ( b.Index or 0 ) end )
			local modHammerGranted = 0
			while modHammerGranted < modExtraRemaining and not IsEmpty( modHammerChoices ) do
				local nextButton = table.remove( modHammerChoices, 1 )
				screen.MODPickedButtons[nextButton] = true
				pcall( MODGrantHammerQuiet, screen, nextButton )
				modHammerGranted = modHammerGranted + 1
			end
		end
	else
		-- 原版双神祝福逻辑（上方 MOD Fechar时恢复原版表现）
		if doubleBoonTrait and doubleBoonTrait.Uses > 0 and ( button.LootData.GodLoot or button.LootData.TreatAsGodLootByShops) and not button.LootData.BlockDoubleBoon and RandomChance(doubleBoonTrait.DoubleBoonChance * GetTotalHeroTraitValue( "LuckMultiplier", { IsMultiplier = true })) then
			local validOtherChoices = {}
			for i, lootbutton in pairs( screen.UpgradeButtons ) do
				if lootbutton ~= button and not lootbutton.Data.TraitToReplace then
					table.insert( validOtherChoices, lootbutton )
				end
			end
			if not IsEmpty( validOtherChoices ) then
				DestroyBoonLootButton( screen, button.Index )
				waitUnmodified(0.8)
				local nextButton = GetRandomValue( validOtherChoices )
				ReduceTraitUses( doubleBoonTrait )
				DoubleBoonPresentation( screen, nextButton )
				CheckNewTraitManaReserveShrineUpgrade( newTrait, { IsGodLoot = true } )
				if HeroHasTrait("ElementalRarityUpgradeBoon") then
					local trait = GetHeroTrait("ElementalRarityUpgradeBoon")
					if trait.Activated and nextButton.Data.Rarity and nextButton.Data.Rarity == "Common" then
						nextButton.LootData.UpgradeOnPick = true
					end
				end
				HandleUpgradeChoiceSelection( screen, nextButton, { DoubleBoonChance = true } )
				return
			end
		end
	end
	local source = screen.Source

	local spawnTarget = nil
	local duplicateOnClose = false
	local name = source.Name
	if source.CanDuplicate and RandomChance( GetTotalHeroTraitValue("DoubleRewardChance") * GetTotalHeroTraitValue( "LuckMultiplier", { IsMultiplier = true })) then
		duplicateOnClose = true
		spawnTarget = SpawnObstacle({ Name = "InvisibleTarget", Group = "Standing", DestinationId = source.ObjectId })
	end
	if source.DestroyOnPickup then
		Destroy({ Id = source.ObjectId })
		RemoveScreenEdgeIndicator( source )
	end
	MapState.RoomRequiredObjects[source.ObjectId] = nil
	if source.LastRewardEligible then
		CurrentRun.LastReward = { Type = "Boon", Name = source.Name, DisplayName = source.Name }
	end

	CloseUpgradeChoiceScreen( screen, button )

	IncrementTableValue( GameState.LootPickups, button.UpgradeName )
	CheckCodexUnlock( "OlympianGods", button.UpgradeName )
	CheckCodexUnlock( "ChthonicGods", button.UpgradeName )
	CheckCodexUnlock( "Items", button.UpgradeName )
	if not screen.SkipUpgradePresentationAndExitUnlock then
		UpgradeAcquiredPresentation( screen, button.LootData )
	end
	CurrentLootData = nil
	CheckAndAddOlympianDuo( source )
	CheckNewTraitManaReserveShrineUpgrade( newTrait, { IsGodLoot = ( button.LootData.GodLoot or button.LootData.TreatAsGodLootByShops ) } )
	if duplicateOnClose and spawnTarget then
		local newLoot = CreateLoot({ Name = name, SpawnPoint = spawnTarget })
		newLoot.CanDuplicate = false
		thread( DoubleRewardPresentation, { ObjectId = newLoot.ObjectId, RewardName = name } )
		Destroy({ Id = spawnTarget })
	end
	if not screen.SkipUpgradePresentationAndExitUnlock then
		waitUnmodified( 0.2, RoomThreadName )
		if CheckRoomExitsReady( CurrentRun.CurrentRoom ) then
			UnlockRoomExits( CurrentRun, CurrentRun.CurrentRoom )
		end
	end

	SetLightBarColor({ PlayerIndex = 1, Color = CurrentRun.Hero.LightBarColor or { 0.0, 0.0, 0.0, 0.0 } })

end

function CloseUpgradeChoiceScreen( screen, button )
	SetConfigOption({ Name = "FreeFormSelectWrapY", Value = false })
	if screen.Components.ShopBackground ~= nil then
		SetAnimation({ DestinationId = screen.Components.ShopBackground.Id, Name = "BoonSelectMelOut" })
	end
	if screen.Components.ShopLightingMelFace ~= nil then
		SetAlpha({ Id = screen.Components.ShopLightingMelFace.Id, Fraction = 0.0, Duration = 0.125, EaseIn = 0.9, EaseOut = 1 })
	end
	if screen.Components.ShopLighting ~= nil then
		SetAnimation({ DestinationId = screen.Components.ShopLighting.Id, Name = "BoonSelectFxOut" })
	end
	for index = 1, GetTotalLootChoices() do
		if screen.Components["PurchaseButton"..index] then
			SetAnimation({ DestinationId = screen.Components["PurchaseButton"..index].Id, Name = "BoonSlotOut" })
		end
	end

	local useableOffButtonIds = {}
	for index = 1, GetTotalLootChoices() do
		if screen.Components["PurchaseButton"..index] and screen.Components["PurchaseButton"..index].Id then
			table.insert(useableOffButtonIds, screen.Components["PurchaseButton"..index].Id)
		end
	end
	UseableOff({ Ids = useableOffButtonIds, ForceHighlightOff = true })
	killTaggedThreads( "RarifyPulse" )
	OnScreenCloseStarted( screen )
	CloseScreen( GetAllIds( screen.Components ), 0.25 )
	AltAspectRatioFramesHide()
	if not button.LootData.SelectionSound then
		PlaySound({ Name = "/SFX/Menu Sounds/GeneralWhooshMENU" })
	else
		PlaySound({ Name = button.LootData.SelectionSound })
	end
	for weaponName, v in pairs( WeaponSetLookups.HeroSecondaryWeaponsLinked ) do
		if MapState.EquippedWeapons[weaponName] then
			SetWeaponProperty({ WeaponName = weaponName, DestinationId = CurrentRun.Hero.ObjectId, Property = "Enabled", Value = true  })
		end
	end
	if screen.MovedRerollUIGroup then
		screen.MovedRerollUIGroup = nil
		RemoveFromGroup({ Id = ScreenAnchors.Reroll, Names = { "Combat_Menu_Overlay" } })
		AddToGroup({ Id = ScreenAnchors.Reroll, Name = "Combat_UI", DrawGroup = true })
	end
	SetPlayerVulnerable( "BoonMenuOpen" )
	CurrentRun.Hero.ExclusiveOnHitFunctionName = nil
	OnScreenCloseFinished( screen )
	ShowCombatUI( screen.Name, { SkipUpdateTraitSummary = true } )

	NotifyResultsTable[ UIData.BoonMenuId ] = screen.SubjectName
	notifyExistingWaiters( UIData.BoonMenuId )
	CheckObjectiveSet( "AdvancedTooltipPrompt" )
	if screen.Source.ForceCommon and not screen.Source.ForceCommonWithoutCurse then
		UseHeroTraitsWithValue( "ForceCommon", true )
	end
	if screen.Source.RarityBoosted and not screen.Source.ForceCommonWithoutCurse then
		UseHeroTraitsWithValue("RarityBonus", true )
	end

	if ( screen.Source.GodLoot or screen.Source.TreatAsGodLootByShops ) and not screen.Source.IgnoreRestrictBoonChoices then
		UseHeroTraitsWithValue( "RestrictBoonChoices", true )
	end
	if screen.Source.UseSwapTrait then
		local forceSwapTrait = HasHeroTraitValue("ForceSwaps")
		if forceSwapTrait and forceSwapTrait.Uses > 0 then
			forceSwapTrait.Uses = forceSwapTrait.Uses - 1
			UpdateTraitNumber( forceSwapTrait )
			if forceSwapTrait.Uses <= 0 then
				RemoveTraitData( CurrentRun.Hero, forceSwapTrait )
			end
		end
	end
	if not IsEmpty(LootObjects)  then
		for itemId, item in pairs( LootObjects ) do
			if IsAlive({ Id = itemId }) then
				if not IsRarityForcedCommon( item.Name ) then
					RandomSynchronize()
					item.RarityChances = GetRarityChances( item )
				end
				item.UpgradeOptions = nil		
				SetTraitsOnLoot( item )
			end
		end
	end
	ScreenAnchors.ChoiceScreen = nil
end


function LogUpgradeChoice( button )
	if CurrentRun == nil then
		return
	end
	if CurrentRun.LootChoiceHistory == nil then
		CurrentRun.LootChoiceHistory = {}
	end

	local depth = 0
	if not IsEmpty(CurrentRun.RoomHistory) then
		depth = TableLength(CurrentRun.RoomHistory)
	end

	local data =
	{
		Depth = depth,
		UpgradeName = button.LootData.Name,
		UpgradeChoices = {}
	}

	if button.LootData.UpgradeOptions == nil then
		return
	end

	for i, upgradeData in pairs(button.LootData.UpgradeOptions) do
		if not upgradeData.Blocked then
			local choiceData =
			{
				Chosen = tostring( upgradeData.ItemName == button.Data.Name or upgradeData.SecondaryItemName == button.Data.Name ),
				Name = tostring(upgradeData.ItemName),
				Rarity = tostring(upgradeData.Rarity),
			}
			if upgradeData.TraitToReplace ~= nil then
				choiceData.TraitToReplace = upgradeData.TraitToReplace
				choiceData.OldRarity = upgradeData.OldRarity
			end
			table.insert( data.UpgradeChoices, choiceData )
		end
	end

	table.insert( CurrentRun.LootChoiceHistory, data )
end

function UpgradeMouseOverUpgradeChoice( screen, button )
	if screen.MouseOverButton == nil then
		return
	end
	local lootData = screen.Source

	if not lootData.GodLoot and not lootData.TreatAsGodLootByShops then
		return
	end
	local components = screen.Components
	local button = screen.MouseOverButton

	local upgradeTraitData = nil
	for _, traitData in ipairs( CurrentRun.Hero.Traits ) do
		if traitData.RarityUpgradeData then
			if not traitData.RarityUpgradeData.LootName and ( button.LootData.GodLoot or button.LootData.TreatAsGodLootByShops) and (not traitData.RarityUpgradeData.RequireNotExcludeFromLastRunBoon or not button.LootData.ExcludeFromLastRunBoon ) then
				if not traitData.RarityUpgradeData.RequireFated  or ( traitData.RarityUpgradeData.RequireFated and IsFateValid()) then 
					upgradeTraitData = traitData
				end
			end
			if lootData.Name == traitData.RarityUpgradeData.LootName then
				-- More specific upgrades always take priority over general ones
				if not traitData.RarityUpgradeData.RequireFated  or ( traitData.RarityUpgradeData.RequireFated and IsFateValid()) then 
					upgradeTraitData = traitData
				end
				break
			end
		end
	end
	
	if not upgradeTraitData or not upgradeTraitData.RarityUpgradeData.Uses or upgradeTraitData.RarityUpgradeData.Uses <= 0 then
		return
	end
	local traitData = button.Data
	if not traitData or ( upgradeTraitData.RarityUpgradeData.MaxRarity and GetRarityValue( traitData.Rarity ) > upgradeTraitData.RarityUpgradeData.MaxRarity ) then
		return
	end
	
	if screen.UpgradedRarity and not upgradeTraitData.RarityUpgradeData.MultiUse then
		return
	end

	if TryUpgradeBoon( lootData, screen, button ) then
		if not IsEmpty(upgradeTraitData.RarityUpgradeData.RarifyVoiceLines) then
			thread( PlayVoiceLines, upgradeTraitData.RarityUpgradeData.RarifyVoiceLines, true )
		end
		upgradeTraitData.RarityUpgradeData.Uses = upgradeTraitData.RarityUpgradeData.Uses - 1
		TraitUIUpdateText( GetHeroTrait( upgradeTraitData.Name ) )	
		if upgradeTraitData.RarityUpgradeData.Uses <= 0 then
			if not upgradeTraitData.Slot then
				RemoveTraitData( CurrentRun.Hero, upgradeTraitData )
			else
				ReduceTraitUses( upgradeTraitData, { Force = true })
			end
			if not upgradeTraitData.LootName and upgradeTraitData.ZeroBonusTrayText then
				upgradeTraitData.CustomName = upgradeTraitData.ZeroBonusTrayText
			end
		end
		screen.UpgradedRarity = true
		local notifyName = "ScreenInput"
		if screen.Name ~= nil then
			notifyName = notifyName..screen.Name
		end
		TeleportCursor({ DestinationId = button.Id, ForceUseCheck = true, })
		killTaggedThreads( "RarifyPulse" )
	end
end

function TryUpgradeBoon( lootData, screen, button )
	if not CheckCooldown("RarifyInputCooldown", 0.45) then
		return
	end
	local components = screen.Components

	local traitData = button.Data
	local sacrificeTrait = traitData.SacrificedTraitName
	local validUpgradeIndex = false
	if lootData.UpgradeOptions ~= nil then
		for i, upgradeData in pairs( lootData.UpgradeOptions ) do
			if not traitData.BlockMenuRarify and traitData.Name == upgradeData.ItemName and GetUpgradedRarity(traitData.Rarity) ~= nil and traitData.RarityLevels[GetUpgradedRarity(traitData.Rarity)] ~= nil then
				upgradeData.Rarity = GetUpgradedRarity(traitData.Rarity)
				validUpgradeIndex = i
			end
		end
	end
	if validUpgradeIndex then
		
		local toDestroy = {}
		local destroyIndexes = {
		"PurchaseButton"..validUpgradeIndex,
		"PurchaseButton"..validUpgradeIndex.. "Lock",
		"PurchaseButton"..validUpgradeIndex.. "Highlight",
		"PurchaseButton"..validUpgradeIndex.. "Icon",
		"PurchaseButton"..validUpgradeIndex.. "ExchangeIcon",
		"PurchaseButton"..validUpgradeIndex.. "ExchangeIconFrame",
		"PurchaseButton"..validUpgradeIndex.. "QuestIcon",
		"PurchaseButton"..validUpgradeIndex.. "PinIcon",
		"PurchaseButton"..validUpgradeIndex.. "ElementIcon",
		"Backing"..validUpgradeIndex,
		"PurchaseButton"..validUpgradeIndex.. "Frame",
		"PurchaseButton"..validUpgradeIndex.. "Patch",
		}
		for i, indexName in pairs( destroyIndexes ) do
			if components[indexName] then
				table.insert(toDestroy, components[indexName].Id)
				components[indexName] = nil
			end
		end
		Destroy({ Ids = toDestroy })
		UpgradeBoonRarityPresentation( button )
		lootData.UpgradeOptions[validUpgradeIndex].StackNum = button.StackNum
		local newButton = CreateUpgradeChoiceButton( screen, lootData, validUpgradeIndex, lootData.UpgradeOptions[validUpgradeIndex])
		if newButton.Data and sacrificeTrait then
			newButton.Data.SacrificedTraitName = sacrificeTrait
		end
		local notifyName = "ScreenInput"
		if screen.Name ~= nil then
			notifyName = notifyName..screen.Name
		end
		if screen.UpgradeButtons then
			screen.UpgradeButtons[validUpgradeIndex] = newButton  
		end
		NotifyOnInteract({ Ids = { newButton.Id }, Notify = notifyName })
		return newButton
	end
end

function MouseOverBlockedButton( component )
	local screen = component.Screen
	if not screen.KeepOpen then
		return
	end
	
	SetAnimation({ DestinationId = screen.Components[component.HighlightKey].Id, Name = "BoonSlotHighlight" })
	PlaySound({ Name = "/SFX/Menu Sounds/GodBoonMenuToggle", Id = component.Id })
end

function MouseOffBlockedButton( component )
	local screen = component.Screen
	SetAnimation({ DestinationId = screen.Components[component.HighlightKey].Id, Name = "BoonHighlightOut" })
end

function MouseOverBoonButton( component )
	local screen = component.Screen
	if not screen.KeepOpen then
		return
	end

	PlaySound({ Name = "/SFX/Menu Sounds/GodBoonMenuToggle", Id = component.Id })
	screen.MouseOverButton = component
	screen.ClipboardText = component.Data.Name
	SetAlpha({ Id = screen.Components.SelectButton.Id, Fraction = 1.0, Duration = 0.2 })
	SetAnimation({ DestinationId = component.Highlight.Id, Name = "BoonSlotHighlight" })
	if screen.Source and screen.Source.ChoiceTextOverride then
		ModifyTextBox({ Id = screen.Components.SelectButton.Id, Text = screen.Source.ChoiceTextOverride })
	elseif component.Data.TraitToReplace ~= nil then
		ModifyTextBox({ Id = screen.Components.SelectButton.Id, Text = "Boon_Sacrifice" })
	else
		ModifyTextBox({ Id = screen.Components.SelectButton.Id, Text = "Boon_Select" })
	end
	
	UpgradeChoiceScreenCheckRarifyButton( screen, component )
end

function MouseOffBoonButton( component )
	local screen = component.Screen
	
	screen.Components.RarifyButton.Visible = nil
	SetAlpha({ Id = screen.Components.SelectButton.Id, Fraction = 0.0, Duration = 0.2 })
	SetAlpha({ Id = screen.Components.RarifyButton.Id, Fraction = 0.0, Duration = 0.2 })
	SetAnimation({ DestinationId = component.Highlight.Id, Name = "BoonHighlightOut" })
end


function UpgradeChoiceScreenCheckRarifyButton( screen, button )
	local textData = {}
	local lootData = button.LootData

	local upgradeTraitData = nil
	local multiUse = false
	for _, traitData in ipairs( CurrentRun.Hero.Traits ) do
		if traitData.RarityUpgradeData then
			if not traitData.RarityUpgradeData.LootName and ( button.LootData.GodLoot or button.LootData.TreatAsGodLootByShops) and (not traitData.RarityUpgradeData.RequireNotExcludeFromLastRunBoon or not button.LootData.ExcludeFromLastRunBoon ) then
				upgradeTraitData = traitData
			end
			if lootData.Name == traitData.RarityUpgradeData.LootName then
				-- More specific upgrades always take priority over general ones
				upgradeTraitData = traitData
				break
			end
		end
	end
	
	local validUpgradeIndex = false
	if  upgradeTraitData and upgradeTraitData.RarityUpgradeData.Uses then
		local uses = upgradeTraitData.RarityUpgradeData.Uses
		if upgradeTraitData.RarityUpgradeData.RequireFated and not IsFateValid() then
			uses = 0
		end
		if uses > 0 then
			local traitData = button.Data
			if traitData.MultiUse then
				multiUse = true
			end
			for i, upgradeData in pairs(lootData.UpgradeOptions) do
				if not traitData.BlockMenuRarify and traitData.Name == upgradeData.ItemName and GetUpgradedRarity(traitData.Rarity) ~= nil and traitData.RarityLevels[GetUpgradedRarity(traitData.Rarity)] ~= nil and GetRarityValue( traitData.Rarity ) <= upgradeTraitData.RarityUpgradeData.MaxRarity then
					upgradeData.Rarity = GetUpgradedRarity(traitData.Rarity)
					validUpgradeIndex = true
				end
			end
		end
	end
	local multiUse = false
	if upgradeTraitData and upgradeTraitData.RarityUpgradeData.MultiUse then
		multiUse = true
	end
	if validUpgradeIndex and (not screen.UpgradedRarity or multiUse) and not screen.TraitTrayOpened then
		local text = "Boon_Upgrade"
		if multiUse then
			text = "Boon_Upgrade_Count"
		end
		screen.Components.RarifyButton.Visible = true
		SetAlpha({ Id = screen.Components.RarifyButton.Id, Fraction = 1.0, Duration = 0.2 })
		ModifyTextBox({ Id = screen.Components.RarifyButton.Id, Text = text, LuaKey = "TempTextData", LuaValue = { Amount = upgradeTraitData.RarityUpgradeData.Uses, MaxAmount = upgradeTraitData.RarityMultiplier } } )
		if not screen.FirstRarifyPrompt then
			thread( PulseContextActionPresentation, screen.Components.RarifyButton, { ThreadName = "RarifyPulse" } )
			screen.FirstRarifyPrompt = true
		end
	else
		screen.Components.RarifyButton.Visible = false
		SetAlpha({ Id = screen.Components.RarifyButton.Id, Fraction = 0.0, Duration = 0.2 })
	end
end


function UpgradeChoiceScreenOpenTraitTray( screen, button )
	screen.TraitTrayOpened = true
	if screen.Components.SelectButton then
		SetAlpha({ Id = screen.Components.SelectButton.Id, Fraction = 0.0, Duration = 0.2 })
	end
	if screen.Components.RerollButton then
		SetAlpha({ Id = screen.Components.RerollButton.Id, Fraction = 0.0, Duration = 0.2 })
	end
	if screen.Components.RarifyButton then
		screen.Components.RarifyButton.Visible = nil
		SetAlpha({ Id = screen.Components.RarifyButton.Id, Fraction = 0.0, Duration = 0.2 })
	end
	if screen.Components.BoonListButton then
		SetAlpha({ Id = screen.Components.BoonListButton.Id, Fraction = 0.0, Duration = 0.2 })
	end
	if screen.Components.RerollIcon then
		SetAlpha({ Id = screen.Components.RerollIcon.Id, Fraction = 0.0, Duration = 0.2 })
	end
	if screen.Components.AcceptButton then
		SetAlpha({ Id = screen.Components.AcceptButton.Id, Fraction = 0.0, Duration = 0.2 })
	end
	if screen.Components.CloseButton then
		SetAlpha({ Id = screen.Components.CloseButton.Id, Fraction = 0.0, Duration = 0.2 })
	end
	SetAlpha({ Id = screen.Components.TraitTrayButton.Id, Fraction = 0.0, Duration = 0.2 })

	for index = 1, GetTotalLootChoices() do
		if screen.Components["PurchaseButton"..index] then
			AddInteractBlock( screen.Components["PurchaseButton"..index], "TraitTray" )
		end
	end

	ShowCombatUI( screen.Name )
	ShowTraitTrayScreen( { HighlightName = screen.TraitToReplaceName, CloseFunctionName = "UpgradeChoiceScreenCloseTraitTray", CloseFunctionArgs = { Screen = screen }, HideInfoButton = true, } )
end

function UpgradeChoiceScreenCloseTraitTray( screen, args )
	local traitTrayScreen = args.Screen
	traitTrayScreen.TraitTrayOpened = false
	HideCombatUI( args.Screen.Name, traitTrayScreen.TraitTrayArgs )
	local upgradeChoiceScreenComponents = args.Screen.Components
	SetAlpha({ Id = upgradeChoiceScreenComponents.TraitTrayButton.Id, Fraction = 1.0, Duration = 0.2 })
	for index = 1, GetTotalLootChoices() do
		if traitTrayScreen.Components["PurchaseButton"..index] then
			RemoveInteractBlock( traitTrayScreen.Components["PurchaseButton"..index], "TraitTray" )
			if index == 1 then
				TeleportCursor({ DestinationId = upgradeChoiceScreenComponents["PurchaseButton"..index].Id, ForceUseCheck = true })
			end
		end
	end
	if upgradeChoiceScreenComponents.RerollButton then
		local cost = upgradeChoiceScreenComponents.RerollButton.Cost
		if args.Screen.Name == "SellTraits" then
			UpdateStoreReroll( args.Screen, CurrentRun.CurrentRoom.SellOptions, "SellTraitScreenReroll" )
		elseif args.Screen.Name == "WellShop" then
			UpdateStoreReroll( args.Screen )
		elseif upgradeChoiceScreenComponents.RerollButton.OnPressedFunctionName ~= nil 
			and cost and CurrentRun.NumRerolls >= cost and cost >= 0 then
			SetAlpha({ Id = upgradeChoiceScreenComponents.RerollButton.Id, Fraction = 1.0, Duration = 0.2 })
		end
	end
	if upgradeChoiceScreenComponents.BoonListButton then
		if upgradeChoiceScreenComponents.BoonListButton.OnPressedFunctionName ~= nil then
			SetAlpha({ Id = upgradeChoiceScreenComponents.BoonListButton.Id, Fraction = 1.0, Duration = 0.2 })
		end
	end
	if upgradeChoiceScreenComponents.AcceptButton then
		if IsUseable({ Id = upgradeChoiceScreenComponents.AcceptButton.Id }) then
			SetAlpha({ Id = upgradeChoiceScreenComponents.AcceptButton.Id, Fraction = 1.0, Duration = 0.2 })
		end
	end
	if upgradeChoiceScreenComponents.CloseButton then
		SetAlpha({ Id = upgradeChoiceScreenComponents.CloseButton.Id, Fraction = 1.0, Duration = 0.2 })
	end
	if HeroHasTrait( "PanelRerollMetaUpgrade" ) and args.Screen.Source and not args.Screen.Source.BlockReroll and upgradeChoiceScreenComponents.RerollIcon then
		ModifyTextBox({ Id = upgradeChoiceScreenComponents.RerollIcon.Id, Text = CurrentRun.NumRerolls, AutoSetDataProperties = false, })
		SetAlpha({ Id = upgradeChoiceScreenComponents.RerollIcon.Id, Duration = HUDScreen.FadeInDuration, Fraction = ConfigOptionCache.HUDOpacity })

	end
end

function UpgradeChoiceScreenCloseBoonInfo( screen, args )
	local upgradeChoiceScreen = args.Screen
	if upgradeChoiceScreen.UpgradeButtons ~= nil then
		for i, button in ipairs( upgradeChoiceScreen.UpgradeButtons ) do
			DestroyTextBox({ Id = button.Id, AffectText = "NeededPinBoonTooltip" })
			DestroyTextBox({ Id = button.Id, AffectText = "NeededPinBoonTooltip_Pinned" })
			if IsBoonRequiredForPins( button.Data.Name ) then
				SetAlpha({ Id = button.PinIcon.Id, Fraction = 1 })
				local tooltipText = "NeededPinBoonTooltip"
				if IsBoonPinned( button.Data.Name ) then
					tooltipText = "NeededPinBoonTooltip_Pinned"
				end
				CreateTextBox({ Id = button.Id, TextSymbolScale = 0, Text = tooltipText, Color = Color.Transparent })
			else
				SetAlpha({ Id = button.PinIcon.Id, Fraction = 0 })
			end
		end
	end
end

function UpgradeChoiceRetaliate( victim, triggerArgs )
	local attacker = triggerArgs.AttackerTable
	if attacker ~= nil then
		Kill( attacker )
	end
end

function AttemptOpenUpgradeChoiceBoonInfo( screen, button )

	local sourceName = screen.Source.Name
	local entryName = nil
	local entryData = nil

	if sourceName == "WeaponUpgrade" then
		for equippedWeaponName, _ in pairs( CurrentRun.Hero.Weapons ) do
			if CodexData.Weapons.Entries[equippedWeaponName] then
				entryName = equippedWeaponName
				entryData = CodexData.Weapons.Entries[entryName]
				break
			end
		end
	else
		for categoryName, categoryData in pairs( CodexData ) do
			if categoryName ~= "Weapons" then
				for codexEntryName, codexEntryData in pairs( categoryData.Entries ) do
					if codexEntryName == sourceName or codexEntryData.BoonInfoEnemyName == sourceName then
						entryName = codexEntryName
						entryData = codexEntryData
						break
					end
				end
			end
		end
	end

	HideTopMenuScreenTooltips({ })
	ShowBoonInfoScreen( { LootName = sourceName, CodexEntryName = entryName, CodexEntryData = entryData, CloseFunctionName = "UpgradeChoiceScreenCloseBoonInfo", CloseFunctionArgs = { Screen = screen } } )

end

function IsBoonRequiredForPins( traitName )
	for i, pin in ipairs( GameState.StoreItemPins ) do
		if pin.Name == traitName then
			return true
		end

		local requirements = TraitRequirements[pin.Name]
		if requirements ~= nil then
			if requirements.OneOf ~= nil then
				if Contains( requirements.OneOf, traitName ) and not ContainsAnyKey( CurrentRun.Hero.TraitDictionary, requirements.OneOf ) then
					return true
				end
			end
			if requirements.TwoOf ~= nil then
				if Contains( requirements.TwoOf, traitName ) then
					local haveCount = 0
					for existingTraitName in pairs( CurrentRun.Hero.TraitDictionary ) do
						if Contains( requirements.TwoOf, existingTraitName ) then
							haveCount = haveCount + 1
						end
					end
					if haveCount < 2 then
						return true
					end
				end
			end
			if requirements.OneFromEachSet ~= nil then
				for j, set in ipairs( requirements.OneFromEachSet ) do
					if Contains( set, traitName ) and not ContainsAnyKey( CurrentRun.Hero.TraitDictionary, set )  then
						return true
					end
				end
			end
		end
	end
	return false
end

function IsBoonPinned( traitName )
	for i, pin in ipairs( GameState.StoreItemPins ) do
		if pin.Name == traitName then
			return true
		end
	end
	return false
end
