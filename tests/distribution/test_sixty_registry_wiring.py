from pathlib import Path
import unittest
ROOT=Path(__file__).resolve().parents[2]
P=ROOT/'src/DalamudPlugin'
E=ROOT/'src/RotationEngine'
def read(p): return p.read_text()
class SixtyRegistryWiring(unittest.TestCase):
    def test_one_registry_all_four_live_sender_entrypoints(self):
        host=read(P/'Plugin.cs')
        gate=host.split('internal static bool AllowsSkill(',1)[1].split('internal static bool RotationEnabledFor',1)[0]
        self.assertIn('HoldsSixtySecondAction(job, sixtyEnabled, row, adjusted, player?.Level ?? 100)',gate)
        self.assertIn('SixtyBurstEnabled(job)',gate)
        self.assertIn('XaiverSixtySecondBurst.UsesLegacyMeleeFlag(job)',host)
        self.assertIn('XaiverJobCombatOptions.HoldsBurst',gate)
        for adapter in ('TankAutoRotation','MeleeAutoRotation','CasterAutoRotation','RangedAutoRotation'):
            s=read(P/'PvE'/f'{adapter}.cs')
            submit=s.split('private unsafe bool Submit(',1)[-1]
            if adapter=='CasterAutoRotation':
                # Its actual final action transfer is inline, not a separate Submit method.
                submit=s.split('if (!choice.Valid || !Plugin.AllowsSkill(choice.Row)',1)
                self.assertEqual(len(submit),2)
                self.assertIn('UseAction(',submit[1])
            else:
                self.assertIn('Plugin.AllowsSkill(action.',submit)
                self.assertLess(submit.index('Plugin.AllowsSkill(action.'),submit.index('UseAction('))
        self.assertIn('XaiverSixtySecondBurst.Holds(job, enabled, row, adjusted, level)',
                      read(E/'PvE/XaiverTankBurstPreparation.cs'))
        self.assertIn('XaiverSixtySecondBurst.Holds(job,false,row,adjusted,level)',
                      read(E/'PvE/XaiverTimelineBurstControl.cs'))

    def test_grouped_overlay_has_no_duplicate_but_preserves_individual_and_descriptor(self):
        ui=read(P/'JobCombatOptionsWindow.cs')
        add=ui.split('void AddSkills(string label',1)[1].split('private void DrawGunbreakerStop',1)[0]
        self.assertIn('SkillRows: ids',add)
        self.assertIn('ReadSaved: cfg => Array.TrueForAll',add)
        self.assertIn('!floatingOverlay ||',add)
        self.assertIn('XaiverSixtySecondBurst.GroupedSkillControl(row,builtForBurstLevel,ids)',add)
        self.assertIn('XaiverSixtySecondBurst.GroupedLegacyOption(row, builtForBurstLevel, flag.ToString())',ui)
        self.assertIn('XaiverSixtySecondBurst.IndividualPreference(job,id,SkillPreference,FlagPreference)',ui)
        draw=ui.split('private void DrawTankAlignment60()',1)[1].split('private void DrawPaladinBurstSubcontrol',1)[0]
        self.assertIn('SetTankAlign60For(row, !enabled)',draw)
        self.assertNotIn('DisabledSkillsByJob',draw)
        self.assertNotIn('NoDemi',draw)
        self.assertNotIn('NoFlourish',draw)
        self.assertNotIn('Gluttony',draw)

    def test_resource_and_committed_fallback_routes_remain(self):
        tank=read(P/'PvE/TankAutoRotation.cs')
        self.assertIn('if (!Plugin.AllowsSkill(baseId, adjusted)) return default;',tank)
        self.assertIn('MaySpendGunbreakerOutsideBurst',tank)
        melee=read(P/'PvE/MeleeAutoRotation.cs')
        self.assertIn('var stardiver = dragoon.LOTDTimer > 0',melee)
        self.assertNotIn('dragoon60 && dragoon.LOTDTimer > 0',melee)
        self.assertIn('First(canGluttony ? Target("Gluttony") : default, soulFiller)',melee)
        self.assertIn('var freeKenkiSpace = sam.Kenki > 50 ? First(kenkiFiller, kenkiBurst) : default;',melee)
        caster=read(P/'PvE/CasterAutoRotation.cs')
        self.assertIn('if (!choice.Valid && demiCurrentlyActive)',caster)
        self.assertIn('choice = First(To("Ruin IV"), Mode(multi is not null ? To(multi) : default, To(single)));',caster)
        self.assertIn('pooling ? default : Mode(To("Painflare"),spender)',caster)
        ranged=read(P/'PvE/RangedLivePreview.cs')
        self.assertIn('if (!Has(XaiverDancerQuickOption.NoFlourish) || standaloneFlourish)',ranged)
        self.assertIn('XaiverRangedRotation.EvaluateDancer',ranged)
        self.assertIn('Plugin.StandaloneSixtyMember(38,16013,local.Level)',ranged)
        self.assertIn('FlourishStandaloneAllowed: standaloneFlourish',ranged)
        dancer=read(E/'Jobs/PhysicalRanged/DNC/Rotation.cs')
        self.assertIn('timing?.FlourishStandaloneAllowed == true',dancer)

    def test_standalone_linked_permission_reaches_ui_and_native_sender_without_reopening_group(self):
        cfg=read(P/'Configuration.cs');host=read(P/'Plugin.cs')
        ui=read(P/'JobCombatOptionsWindow.cs');panel=read(P/'XaiverSkillPanel.cs')
        self.assertIn('Standalone60ByJob { get; set; } = new()',cfg)
        self.assertIn('ClearSixtyStandalone(job);',cfg)
        self.assertIn('if(flag==XaiverMeleeQuickOption.No60)configuration.ClearSixtyStandalone(row)',ui)
        self.assertIn('configuration.SetSixtyStandalone(row,members,enabled)',ui)
        self.assertIn('if(linked60)SetLinkedMembers(ids,!shown)',ui)
        self.assertIn('config.SavedSixtyMemberEnabled(job,burstLevel,id)',panel)
        self.assertIn('config.SetSixtyStandalone(job,family,enabled)',panel)
        self.assertIn('!StandaloneSixtyMember(job,sixtyRow,player?.Level??100)',host)
        self.assertIn('SixtyMasterTimelineControlled(job)',host)
        melee=read(P/'PvE/MeleeAutoRotation.cs')
        for condition in ['ninjaKassatsu60=ninja60||Plugin.StandaloneSixtyMember(job,2264',
                          'ninjaStrike60=ninja60||Plugin.StandaloneSixtyMember(job,actor.Level>=92?36958u:2258u',
                          'var lance60=Plugin.SixtyMemberEnabled(job,85',
                          'var geir60=Plugin.SixtyMemberEnabled(job,3555',
                          '||Plugin.StandaloneSixtyMember(job,24393']:
            self.assertIn(condition,melee)
        caster=read(P/'PvE/CasterAutoRotation.cs')
        self.assertIn('summoner.HasAetherflowStacks\n                        ? SmnOption(XaiverSummonerQuickOption.NoAetherflow)||pooling ? default : Mode(To("Painflare"),spender)',caster)
        self.assertIn('Plugin.StandaloneSixtyMember(27,16508,actor.Level)||Plugin.StandaloneSixtyMember(27,16510,actor.Level)',caster)
