using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Unicode;

namespace Xaiver.Dalamud;

internal static partial class UiZhTw
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["None"] = "無", ["Tank"] = "坦克", ["Healer"] = "治療", ["Melee"] = "近戰",
        ["Physical ranged"] = "遠程物理", ["Caster"] = "遠程魔法",
        ["PLD"] = "騎士", ["WAR"] = "戰士", ["DRK"] = "暗黑騎士", ["GNB"] = "絕槍戰士",
        ["WHM"] = "白魔道士", ["SCH"] = "學者", ["AST"] = "占星術師", ["SGE"] = "賢者",
        ["MNK"] = "武僧", ["DRG"] = "龍騎士", ["NIN"] = "忍者", ["SAM"] = "武士",
        ["RPR"] = "奪魂者", ["VPR"] = "毒蛇劍士",
        ["BRD"] = "吟遊詩人", ["MCH"] = "機工士", ["DNC"] = "舞者",
        ["BLM"] = "黑魔道士", ["SMN"] = "召喚士", ["RDM"] = "赤魔道士", ["PCT"] = "繪靈法師",
        ["Piercing Talon"] = "貫穿尖", ["Throwing Dagger"] = "飛刀",
        ["Scathe"] = "崩潰", ["Summon Eos"] = "朝日召喚", ["Enpi"] = "燕飛",
        ["Soulsow"] = "播魂種", ["Harvest Moon"] = "收穫月", ["Harpe"] = "勾刃",
        ["Gcd"] = "公共冷卻", ["OffGcd"] = "插技", ["Reassemble"] = "整備",
        ["ContinueOverheatSingleTarget"] = "繼續單體過熱", ["ContinueOverheatArea"] = "繼續群體過熱",
        ["UsePreparedTool"] = "使用已整備的機械技能", ["UseDrill"] = "鑽頭",
        ["UseAirAnchor"] = "空氣錨", ["UseChainsaw"] = "迴轉飛鋸", ["UseExcavator"] = "掘地飛輪",
        ["UseFullMetalField"] = "全金屬爆發", ["ContinueCombo"] = "繼續連擊",
        ["UseWildfire"] = "野火", ["ActivateHypercharge"] = "超荷", ["DeployAutomatonQueen"] = "部署后型自走人偶",
        ["UseSingleTargetChargeAction"] = "使用單體充能技能", ["UseAreaChargeAction"] = "使用群體充能技能",
        ["UseBarrelStabilizer"] = "槍管加熱", ["Barrel Stabilizer"] = "槍管加熱", ["Full Metal Field"] = "全金屬爆發", ["UseAreaFiller"] = "群體填充技",
        ["Split Shot"] = "分裂彈", ["Slug Shot"] = "獨頭彈", ["Clean Shot"] = "狙擊彈",
        ["Heated Split Shot"] = "熱分裂彈", ["Heated Slug Shot"] = "熱獨頭彈", ["Heated Clean Shot"] = "熱狙擊彈",
        ["Heat Blast"] = "高熱衝擊波", ["Blazing Shot"] = "烈焰彈", ["Hypercharge"] = "超荷", ["Drill"] = "鑽頭",
        ["Hot Shot"] = "熱彈", ["Air Anchor"] = "空氣錨", ["Chain Saw"] = "迴轉飛鋸", ["Excavator"] = "掘地飛輪",
        ["Rook Autoturret"] = "車型浮游砲塔", ["Automaton Queen"] = "后型自走人偶",
        ["Gauss Round"] = "虹吸彈", ["Double Check"] = "雙將", ["Ricochet"] = "跳彈射擊", ["Checkmate"] = "將死",
        ["Fast Blade"] = "先鋒劍", ["Riot Blade"] = "暴亂劍",
        ["Goring Blade"] = "瀝血劍", ["Blade of Honor"] = "榮耀之劍", ["Shield Lob"] = "投盾",
        ["Rage of Halone"] = "戰女神之怒", ["Royal Authority"] = "王權劍",
        ["Total Eclipse"] = "日全蝕", ["Prominence"] = "日珥斬",
        ["Holy Spirit"] = "聖靈", ["Holy Circle"] = "聖環",
        ["Confiteor"] = "悔罪", ["Blade of Faith"] = "信念之劍",
        ["Blade of Truth"] = "真理之劍", ["Blade of Valor"] = "英勇之劍",
        ["Heavy Swing"] = "重劈", ["Maim"] = "凶殘裂",
        ["Storm's Path"] = "暴風斬", ["Storm's Eye"] = "暴風碎",
        ["Fell Cleave"] = "裂石飛環", ["Decimate"] = "地毀人亡",
        ["Hard Slash"] = "重斬", ["Syphon Strike"] = "吸收斬", ["Souleater"] = "噬魂斬",
        ["Keen Edge"] = "利刃斬", ["Brutal Shell"] = "殘暴彈", ["Solid Barrel"] = "迅連斬",
        ["Burst Strike"] = "爆發擊", ["Fated Circle"] = "命運之環", ["Double Down"] = "倍攻", ["No Mercy"] = "無情",
        ["Technical Step"] = "技巧舞步", ["Standard Finish"] = "標準舞步結束",
        ["Technical Finish"] = "技巧舞步結束",
        ["Emboite"] = "薔薇曲腳步", ["Entrechat"] = "小鳥交疊跳", ["Jete"] = "綠葉小踢腿", ["Pirouette"] = "金冠趾尖轉",
        ["The Wanderer's Minuet"] = "放浪神的小步舞曲", ["Mage's Ballad"] = "賢者的敘事謠", ["Army's Paeon"] = "軍神的讚美歌",
        ["Venomous Bite"] = "毒咬箭", ["Caustic Bite"] = "烈毒咬箭", ["Windbite"] = "風蝕箭", ["Stormbite"] = "狂風蝕箭", ["Iron Jaws"] = "伶牙俐齒",
        ["Empyreal Arrow"] = "九天連箭", ["Sidewinder"] = "側風誘導箭",
        ["Wildfire"] = "野火", ["Spread Shot"] = "散射", ["Scattergun"] = "霰彈槍",
        ["Auto Crossbow"] = "自動連弩", ["Bioblaster"] = "毒化衝擊",
        ["Heavy Shot"] = "強力射擊", ["Burst Shot"] = "爆裂射擊", ["Quick Nock"] = "連珠箭",
        ["Ladonsbite"] = "百首龍牙箭", ["Straight Shot"] = "直線射擊", ["Refulgent Arrow"] = "輝煌箭",
        ["Wide Volley"] = "廣域群射", ["Shadowbite"] = "影噬箭", ["Apex Arrow"] = "絕峰箭", ["Blast Arrow"] = "爆破箭",
        ["Pitch Perfect"] = "完美音調", ["Bloodletter"] = "失血箭", ["Heartbreak Shot"] = "碎心箭",
        ["Rain of Death"] = "死亡箭雨", ["Wanderer"] = "放浪神的小步舞曲",
        ["Mage"] = "賢者的敘事謠", ["Army"] = "軍神的讚美歌",
        ["WanderersMinuet"] = "放浪神的小步舞曲", ["MagesBallad"] = "賢者的敘事謠", ["ArmysPaeon"] = "軍神的讚美歌",
        ["Cascade"] = "瀑瀉", ["Fountain"] = "噴泉", ["Windmill"] = "風車", ["Bladeshower"] = "落刃雨",
        ["Fountainfall"] = "墜噴泉", ["Reverse Cascade"] = "逆瀑瀉", ["Bloodshower"] = "落血雨",
        ["Rising Windmill"] = "升風車", ["Saber Dance"] = "劍舞", ["Dance of the Dawn"] = "拂曉舞",
        ["Standard Step"] = "標準舞步", ["Tillana"] = "提拉納", ["Starfall Dance"] = "流星舞",
        ["Last Dance"] = "落幕舞", ["Finishing Move"] = "結束動作",
        ["Fan Dance"] = "扇舞・序", ["Fan Dance II"] = "扇舞・破", ["Fan Dance III"] = "扇舞・急", ["Fan Dance IV"] = "扇舞・終",
        ["SingleCombo"] = "單體連擊", ["AreaCombo"] = "群體連擊", ["SingleFiller"] = "單體填充技", ["AreaFiller"] = "群體填充技",
        ["HolySpirit"] = "聖靈", ["HolyCircle"] = "聖環", ["Sheltron"] = "盾陣",
        ["BeastSingleSpender"] = "消耗獸魂（單體）", ["BeastAreaSpender"] = "消耗獸魂（群體）",
        ["InnerRelease"] = "原初的解放", ["Infuriate"] = "戰嚎", ["Bloodspiller"] = "血濺",
        ["Quietus"] = "寂滅", ["Edge"] = "暗影鋒", ["Flood"] = "暗影波動", ["TheBlackestNight"] = "至黑之夜",
        ["BurstStrike"] = "爆發擊", ["FatedCircle"] = "命運之環", ["GnashingFang"] = "烈牙",
        ["DoubleDown"] = "倍攻", ["Continuation"] = "續劍", ["NoMercy"] = "無情",
        ["SingleDamage"] = "單體傷害", ["AreaDamage"] = "群體傷害", ["SingleHealingSpell"] = "單體治療法術",
        ["PartyHealingSpell"] = "隊伍治療法術", ["AfflatusSolace"] = "安慰之心", ["AfflatusRapture"] = "狂喜之心",
        ["AfflatusMisery"] = "苦難之心", ["Tetragrammaton"] = "神名", ["Assize"] = "法令", ["PresenceOfMind"] = "神速詠唱",
        ["Lustrate"] = "生命活性法", ["Indomitability"] = "不屈不撓之策", ["Aetherflow"] = "乙太超流",
        ["EnergyDrain"] = "能量吸收", ["ChainStratagem"] = "連環計", ["EssentialDignity"] = "先天稟賦",
        ["CelestialOpposition"] = "天星對沖", ["Divination"] = "占卜",
        ["Astral Draw"] = "星極抽卡", ["Umbral Draw"] = "靈極抽卡",
        ["The Balance"] = "太陽神之衡", ["The Spear"] = "戰爭神之槍", ["Lord of Crowns"] = "王冠之領主", ["Druochole"] = "靈橡清汁",
        ["Ixochole"] = "寄生清汁", ["Rhizomata"] = "根素", ["Toxikon"] = "箭毒", ["Phlegma"] = "發炎",
        ["Xenoglossy"] = "異言", ["Foul"] = "穢濁", ["FirePhaseSpell"] = "星極火法術",
        ["IcePhaseSpell"] = "靈極冰法術", ["Amplifier"] = "詳述", ["DemiSummon"] = "半神召喚",
        ["ElementalSummon"] = "晶石召喚", ["ElementalSpell"] = "晶石法術", ["EnergySiphon"] = "能量虹吸",
        ["Fester"] = "潰爛爆發", ["Painflare"] = "痛苦火光", ["MeleeStarter"] = "近戰連擊起手",
        ["AreaMeleeStarter"] = "群體近戰起手", ["MeleeFollowUp"] = "近戰連擊後續", ["Verholy"] = "赤神聖",
        ["Verflare"] = "赤火光", ["ScorchOrResolution"] = "焦熱／決斷", ["Embolden"] = "鼓勵",
        ["CometInBlack"] = "黑色彗星", ["HolyInWhite"] = "白色神聖", ["SubtractivePalette"] = "減色調和", ["StarryMuse"] = "星空構想",
        ["MasterfulBlitz"] = "必殺技", ["SingleChakra"] = "消耗鬥氣（單體）", ["AreaChakra"] = "消耗鬥氣（群體）", ["Brotherhood"] = "義結金蘭",
        ["Geirskogul"] = "武神槍", ["Nastrond"] = "死者之岸", ["Stardiver"] = "墜星衝", ["BattleLitany"] = "戰鬥連禱",
        ["Ninjutsu"] = "忍術", ["SingleNinki"] = "消耗忍氣（單體）", ["AreaNinki"] = "消耗忍氣（群體）", ["Bunshin"] = "分身術",
        ["Iaijutsu"] = "居合術", ["TsubameGaeshi"] = "燕返", ["Shinten"] = "震天", ["Kyuten"] = "九天",
        ["ShroudFollowUp"] = "夜遊魂後續技", ["BloodStalk"] = "隱匿揮割", ["GrimSwathe"] = "暴食揮割",
        ["Enshroud"] = "夜遊魂衣", ["Reawaken"] = "祖靈降臨", ["ReawakenFollowUp"] = "祖靈降臨後續技", ["SerpentsIre"] = "蛇靈氣",
        ["Resource is capped."] = "資源已達上限。", ["Health is zero."] = "血量為零。",
        ["Multiple mitigation effects reported; review overlap."] = "偵測到多個減傷效果，請檢查是否重疊。",
        ["MP is below the configured reserve."] = "MP 低於設定的保留值。",
        ["Soul Voice is capped."] = "靈魂之聲已滿。", ["No remaining song duration."] = "目前沒有剩餘的歌曲時間。",
        ["Remaining song duration exceeds the configured comparison interval."] = "歌曲剩餘時間超出設定的比較區間。",
        ["Esprit is capped."] = "伶俐量譜已滿。", ["Fourfold Feathers are capped."] = "幻扇已滿。",
        ["Dance sequence is active."] = "舞步進行中。",
        ["Overheat: consider Blazing Shot for a single target."] = "過熱中：單體可考慮烈焰彈。",
        ["Overheat: consider Heat Blast for a single target."] = "過熱中：單體可考慮熱衝擊。",
        ["Heat can pay for Hypercharge. Check the hotbar before using it."] = "熱量足夠使用超荷，施放前請確認快捷列。",
        ["Battery can deploy Automaton Queen."] = "電量足夠部署后型自走人偶。",
        ["Battery can deploy Rook Autoturret."] = "電量足夠部署車型浮游砲塔。",
        ["Combat target is unavailable."] = "目前沒有可用的戰鬥目標。",
        ["No verified semantic GCD candidate is ready."] = "尚無確認就緒的公共冷卻技能。",
        ["Continue the active Overheat sequence with its AoE action."] = "用群體技能繼續過熱循環。",
        ["Continue the active Overheat sequence with its single-target action."] = "用單體技能繼續過熱循環。",
        ["Use the highest-priority ready tool for the selected target mode."] = "依目標模式使用優先級最高且已就緒的機械技能。",
        ["Continue the AoE combo."] = "繼續群體連擊。", ["Continue the single-target combo."] = "繼續單體連擊。",
        ["Use the ready level-adjusted AoE filler."] = "使用符合目前等級且已就緒的群體填充技。",
        ["Use the legacy filler readiness signal in AoE mode."] = "群體模式缺少填充技的個別就緒資料，沿用原有的就緒訊號。",
        ["No legal off-global-cooldown weave slot is available."] = "目前沒有可用的插技時機。",
        ["No legal weave slot is available for a second off-global-cooldown action."] = "目前沒有可插入第二個技能的時機。",
        ["Global cooldown is not ready."] = "公共冷卻尚未就緒。",
        ["Wildfire is enabled and the target is valid."] = "野火已啟用，且目標有效。",
        ["Barrel Stabilizer is ready and its Hypercharged status is not already active."] = "槍管加熱已就緒，超荷狀態未生效。",
        ["Battery meets the configured Queen deployment threshold."] = "電量已達后型自走人偶的部署門檻。",
        ["Heat meets the configured Hypercharge threshold."] = "熱量已達設定的超荷門檻。",
        ["Use a ready single-target charge action under the configured charge policy."] = "依充能設定施放已就緒的單體技能。",
        ["Use a ready area charge action under the configured charge policy."] = "依充能設定施放已就緒的群體技能。",
        ["No eligible off-global-cooldown action is ready."] = "沒有可插入的技能已就緒。",
        ["Only one legal weave slot is available; lower-priority oGCD candidates were deferred."] = "只剩一個可用的插技時機，延後較低優先的技能。",
        ["No second eligible off-global-cooldown action is ready."] = "沒有第二個可插入的技能。",
        ["Atonement"] = "贖罪劍",
        ["Supplication"] = "祈告劍",
        ["Sepulchre"] = "葬送劍",
        ["Fight or Flight"] = "戰逃反應",
        ["Requiescat"] = "安魂祈禱",
        ["Imperator"] = "絕對統治",
        ["Circle of Scorn"] = "厄運流轉",
        ["Spirits Within"] = "深奧之靈",
        ["Expiacion"] = "償贖劍",
        ["Overpower"] = "超壓斧",
        ["Mythril Tempest"] = "秘銀暴風",
        ["Inner Beast"] = "原初之魂",
        ["Steel Cyclone"] = "鋼鐵旋風",
        ["Inner Chaos"] = "狂魂",
        ["Chaotic Cyclone"] = "混沌旋風",
        ["Berserk"] = "狂暴",
        ["Inner Release"] = "原初的解放",
        ["Upheaval"] = "動亂",
        ["Orogeny"] = "群山隆起",
        ["Unleash"] = "釋放",
        ["Stalwart Soul"] = "剛魂",
        ["Scarlet Delirium"] = "血紅亂",
        ["Comeuppance"] = "報應",
        ["Torcleaver"] = "戮山",
        ["Impalement"] = "刺穿",
        ["Flood of Darkness"] = "暗黑波動",
        ["Flood of Shadow"] = "暗影波動",
        ["Edge of Darkness"] = "暗黑鋒",
        ["Edge of Shadow"] = "暗影鋒",
        ["Blood Weapon"] = "嗜血",
        ["Delirium"] = "血亂",
        ["Salted Earth"] = "腐穢大地", ["Salt and Darkness"] = "腐穢黑暗", ["Unmend"] = "傷殘",
        ["Carve and Spit"] = "精雕怒斬",
        ["Abyssal Drain"] = "吸血深淵",
        ["Living Shadow"] = "掠影示現",
        ["Demon Slice"] = "惡魔切",
        ["Demon Slaughter"] = "惡魔殺",
        ["Gnashing Fang"] = "烈牙",
        ["Savage Claw"] = "猛獸爪",
        ["Wicked Talon"] = "凶禽爪",
        ["Jugular Rip"] = "撕喉",
        ["Abdomen Tear"] = "裂膛",
        ["Eye Gouge"] = "穿目",
        ["Hypervelocity"] = "超高速",
        ["Fated Brand"] = "命運之印",
        ["Danger Zone"] = "危險帶",
        ["Blasting Zone"] = "爆破領域",
        ["Bow Shock"] = "弓形衝波",
        ["Sonic Break"] = "音速破",
        ["Bloodfest"] = "血壤",
        ["Reign of Beasts"] = "崛起之心",
        ["Noble Blood"] = "支配之心",
        ["Lion Heart"] = "終結之心",
        ["Stone"] = "巨岩",
        ["Glare"] = "閃耀",
        ["Holy"] = "神聖",
        ["Cure"] = "療傷",
        ["Medica"] = "醫治",
        ["Afflatus Solace"] = "安慰之心",
        ["Afflatus Rapture"] = "狂喜之心",
        ["Afflatus Misery"] = "苦難之心",
        ["Presence of Mind"] = "神速詠唱",
        ["Lucid Dreaming"] = "醒夢",
        ["Ruin"] = "毀滅",
        ["Broil"] = "氣炎法",
        ["Art of War"] = "破陣法",
        ["Physick"] = "醫術",
        ["Adloquium"] = "鼓舞激勵之策",
        ["Succor"] = "士氣高揚之策",
        ["Concitation"] = "意氣軒昂之策",
        ["Energy Drain"] = "吸取能量",
        ["Malefic"] = "凶星",
        ["Fall Malefic"] = "落陷凶星",
        ["Gravity"] = "重力",
        ["Benefic"] = "吉星",
        ["Helios"] = "陽星",
        ["Essential Dignity"] = "先天稟賦",
        ["Celestial Opposition"] = "天星衝日",
        ["Lightspeed"] = "光速",
        ["Dosis"] = "注藥",
        ["Toxikon II"] = "箭毒II",
        ["Dyskrasia"] = "失衡",
        ["Phlegma II"] = "發炎II",
        ["Phlegma III"] = "發炎III",
        ["Diagnosis"] = "診斷",
        ["Prognosis"] = "預後",
        ["Fire"] = "火焰",
        ["Blizzard"] = "暴雪",
        ["Freeze"] = "冰寒",
        ["Despair"] = "絕望",
        ["Flare"] = "火光",
        ["Flare Star"] = "耀星",
        ["Paradox"] = "悖論",
        ["Transpose"] = "星靈移位",
        ["Ley Lines"] = "黑魔紋",
        ["Triplecast"] = "三連詠唱",
        ["Fire in Red"] = "火焰之紅",
        ["Aero in Green"] = "勁風之綠",
        ["Water in Blue"] = "水花之藍",
        ["Blizzard in Cyan"] = "暴雪之藍青",
        ["Stone in Yellow"] = "巨岩之純黃",
        ["Thunder in Magenta"] = "雷電之品紅",
        ["Holy in White"] = "神聖之白",
        ["Comet in Black"] = "隕星之黑",
        ["Subtractive Palette"] = "減色混合",
        ["Starry Muse"] = "星空構想",
        ["Jolt"] = "搖盪",
        ["Verthunder"] = "赤雷電",
        ["Veraero"] = "赤勁風",
        ["Verfire"] = "赤火焰",
        ["Verstone"] = "赤巨岩",
        ["Scatter"] = "散碎",
        ["Impact"] = "衝擊",
        ["Riposte"] = "回刺",
        ["Enchanted Riposte"] = "魔回刺",
        ["Zwerchhau"] = "交擊斬",
        ["Enchanted Zwerchhau"] = "魔交擊斬",
        ["Redoublement"] = "連攻",
        ["Enchanted Redoublement"] = "魔連攻",
        ["Moulinet"] = "劃圓斬",
        ["Enchanted Moulinet"] = "魔劃圓斬・一段",
        ["Scorch"] = "焦熱",
        ["Resolution"] = "決斷",
        ["Acceleration"] = "促進",
        ["Manafication"] = "魔元化",
        ["Fleche"] = "飛刺",
        ["Contre Sixte"] = "六分反擊",
        ["Outburst"] = "迸裂",
        ["Tri-disaster"] = "三重災禍",
        ["Aethercharge"] = "乙太蓄能",
        ["Dreadwyrm Trance"] = "龍神附體",
        ["Summon Bahamut"] = "龍神召喚",
        ["Summon Phoenix"] = "鳳凰召喚",
        ["Summon Solar Bahamut"] = "烈日龍神召喚",
        ["Astral Impulse"] = "星極脈衝",
        ["Astral Flare"] = "星極火光",
        ["Umbral Impulse"] = "靈極脈衝",
        ["Umbral Flare"] = "靈極火光",
        ["Fountain of Fire"] = "靈泉之炎",
        ["Brand of Purgatory"] = "煉獄之炎",
        ["Gemshine"] = "寶石耀",
        ["Precious Brilliance"] = "寶石輝",
        ["Energy Siphon"] = "能量抽取",
        ["Necrotize"] = "壞死爆發",
        ["Enkindle Bahamut"] = "龍神迸發",
        ["Enkindle Phoenix"] = "鳳凰迸發",
        ["Enkindle Solar Bahamut"] = "烈日龍神迸發",
        ["Masterful Blitz"] = "必殺技",
        ["Battle Litany"] = "戰鬥連禱",
        ["Blood Stalk"] = "隱匿揮割",
        ["Grim Swathe"] = "束縛揮割",
        ["Serpent's Ire"] = "蛇靈氣",
        ["Bootshine"] = "連擊",
        ["Dragon Kick"] = "雙龍腳",
        ["True Strike"] = "正拳",
        ["Twin Snakes"] = "雙掌打",
        ["Snap Punch"] = "崩拳",
        ["Demolish"] = "破碎拳",
        ["True Thrust"] = "精準刺",
        ["Vorpal Thrust"] = "貫通刺",
        ["Full Thrust"] = "直刺",
        ["Doom Spike"] = "死天槍",
        ["Disembowel"] = "開膛槍",
        ["Spinning Edge"] = "雙刃旋",
        ["Gust Slash"] = "絕風",
        ["Aeolian Edge"] = "旋風刃",
        ["Armor Crush"] = "強甲破點突",
        ["Death Blossom"] = "血雨飛花",
        ["Ten"] = "天之印",
        ["Chi"] = "地之印",
        ["Fuma Shuriken"] = "風魔手裏劍",
        ["Raiton"] = "雷遁之術",
        ["Katon"] = "火遁之術",
        ["Suiton"] = "水遁之術", ["Doton"] = "土遁之術", ["Ten Chi Jin"] = "天地人",
        ["Tenri Jindo"] = "天理人道", ["Meisui"] = "命水",
        ["Rabbit Medium"] = "通靈之術",
        ["Hakaze"] = "刃風",
        ["Gyofu"] = "曉風", ["Hissatsu: Gyoten"] = "必殺劍・曉天",
        ["Jinpu"] = "陣風",
        ["Shifu"] = "士風",
        ["Gekko"] = "月光",
        ["Kasha"] = "花車",
        ["Yukikaze"] = "雪風",
        ["Higanbana"] = "彼岸花",
        ["Tenka Goken"] = "天下五劍",
        ["Midare Setsugekka"] = "紛亂雪月花",
        ["Tsubame-gaeshi"] = "燕回返",
        ["Meikyo Shisui"] = "明鏡止水",
        ["Ikishoten"] = "意氣衝天",
        ["Slice"] = "切割",
        ["Waxing Slice"] = "增盈切割",
        ["Infernal Slice"] = "地獄切割",
        ["Soul Slice"] = "靈魂切片",
        ["Soul Scythe"] = "靈魂鐮刀",
        ["Gluttony"] = "暴食",
        ["Arcane Circle"] = "神秘環",
        ["Steel Fangs"] = "壹之牙【咬創】",
        ["Reaving Fangs"] = "壹之牙【穿裂】",
        ["Ouroboros"] = "祖靈大蛇牙",
        ["Serpent's Tail"] = "蛇尾術",
        ["Winged Muse"] = "翅膀構想",
        ["Grand Impact"] = "顯貴衝擊",
        ["Searing Light"] = "灼熱之光",
        ["Rainbow Drip"] = "彩虹點滴",
    };

    private static readonly Dictionary<string, string> LookFamilies = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Neutral"] = "石墨極簡", ["Amethyst Gold"] = "黑金紫晶", ["Aurora"] = "極光深海",
        ["Eorzea"] = "旅者羊皮紙", ["High contrast"] = "霓虹高對比",
        ["Aurora Terminal"] = "極光終端", ["Carbon Pulse"] = "碳纖脈衝",
        ["Quantum Violet"] = "量子紫域", ["Titanium Orbit"] = "星艦鈦白",
        ["Abyssal Sapphire"] = "深海藍曜", ["Emerald Sanctuary"] = "翡翠幻境",
        ["Crimson Sovereign"] = "緋紅王座", ["Lunar Frost"] = "月白霜銀", ["Amber Eclipse"] = "琥珀星燼",
    };

    internal static string Label(string value)
    {
        // The offline ranged planners return intent identifiers, not Action sheet names.
        value = value switch
        {
            "ApexArrow" => "Apex Arrow",
            "EmpyrealArrow" => "Empyreal Arrow",
            "SaberDance" => "Saber Dance",
            "TechnicalStep" => "Technical Step",
            "FanDance" => "Fan Dance",
            "FanDanceII" => "Fan Dance II",
            _ => value
        };
        const string prepared = "Spend Reassemble on ";
        if (value.StartsWith(prepared, StringComparison.Ordinal))
            return $"在{Label(value[prepared.Length..].TrimEnd('.'))}上消耗整備。";
        // The job guide uses one title per finisher; success counts are effects, not separate guide names.
        if (value.Equals("Double Standard Finish", StringComparison.OrdinalIgnoreCase)) value = "Standard Finish";
        else if (value.Equals("Quadruple Technical Finish", StringComparison.OrdinalIgnoreCase)) value = "Technical Finish";
        if (OfficialPveActionNames.TryGetValue(value, out var official)) return official;
        if (Labels.TryGetValue(value, out var localized)) return localized;
        var split = value.LastIndexOf(' ');
        if (split > 0 && Labels.TryGetValue(value[..split], out localized))
        {
            var suffix = value[(split + 1)..] switch
            {
                "II" => "二式", "III" => "三式", "IV" => "四式", _ => null,
            };
            if (suffix is not null) return localized + suffix;
        }
        return value;
    }

    // A missing PvP translation must not silently display the PvE name of a different action.
    internal static string PvpLabel(string value, string? clientName = null) =>
        OfficialPvpActionNames.TryGetValue(value, out var title) ? title : clientName ?? value;

    internal static string LookFamilyName(string family) =>
        LookFamilies.TryGetValue(family, out var name) ? name : family;

    internal static string LookName(string persistedName)
    {
        var light = persistedName.EndsWith(" Light", StringComparison.OrdinalIgnoreCase);
        var key = light ? persistedName[..^6] : persistedName;
        return LookFamilies.TryGetValue(key, out var name) ? $"{name}・{(light ? "晝出" : "夜幕")}" : persistedName;
    }

    // Normalize only the search index, never the displayed names or action identities.
    internal static string SearchKey(string value) => value.Trim().Normalize(NormalizationForm.FormKC);

    internal static string YesNo(bool value) => value ? "是" : "否";
    // Cover complete BMP CJK blocks instead of maintaining a list of characters seen in source.
    // CJK Extension A also covers less common characters in game-provided names.
    internal static UnicodeRange[] FontRanges() =>
    [
        new(0x0020, 0x00e0), // Latin and basic symbols
        new(0x0100, 0x0080), // Latin Extended-A where supported, e.g. œ and ō
        new(0x0300, 0x0002), // Combining grave and acute
        new(0x0304, 0x0001), // Combining macron
        new(0x03b1, 0x0002), // Greek alpha and beta in official TEA action names
        new(0x2000, 0x0070), // General punctuation
        new(0x2190, 0x0070), // Arrows
        new(0x2212, 0x0001), // Minus sign in countdowns
        new(0x2264, 0x0002), // Comparison operators in timing notes
        new(0x2500, 0x0080), // Box drawing characters used in timeline labels
        new(0x25a0, 0x0060), // Geometric marks, including hollow and filled indicators
        new(0x2713, 0x0001), // Check mark
        new(0x3000, 0x0130), // CJK punctuation, kana and Bopomofo
        new(0x31a0, 0x0050), // Bopomofo Extended and CJK strokes
        new(0x31f0, 0x0010), // Katakana phonetic extensions
        new(0x3400, 0x19c0), // CJK Extension A
        new(0x4e00, 0x5200), // CJK Unified Ideographs
        new(0xf900, 0x0200), // CJK compatibility ideographs
        new(0xfe30, 0x0020), // CJK compatibility forms
        new(0xff00, 0x00f0), // Fullwidth forms
    ];
}
