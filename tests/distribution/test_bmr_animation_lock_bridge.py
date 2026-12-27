from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[2]
PLUGIN=ROOT/'src/DalamudPlugin'
BRIDGE=(PLUGIN/'PvE/XaiverBmrAnimationLockDelegation.cs').read_text(encoding='utf-8')
LEASE=(ROOT/'src/RotationEngine/PvE/XaiverBmrAnimationLockLease.cs').read_text(encoding='utf-8')
HOST=(PLUGIN/'Plugin.cs').read_text(encoding='utf-8')
STATUS=(PLUGIN/'StatusWindow.cs').read_text(encoding='utf-8')

class BmrAnimationLockBridgeTests(unittest.TestCase):
    def test_session_only_under_existing_skill_queue(self):
        queue=HOST.split('private void DrawManualMacroQueue()',1)[1].split('private void SetManualMacroQueue',1)[0]
        self.assertIn('XaiverManualMacroQueuePanel.Draw',queue)
        self.assertIn('bmrAnimationLock.Draw();',queue)
        self.assertIn('DrawManualMacroQueue?.Invoke();',STATUS)
        self.assertNotIn('AnimationLock', (PLUGIN/'Configuration.cs').read_text(encoding='utf-8'))
        self.assertIn('Interlocked.Exchange(ref userRequest, checkedNow ? 1 : -1)',BRIDGE)
        self.assertEqual(BRIDGE.count('lease.Acquire('),1)
        self.assertIn('if (request > 0 && !lease.Pending)',BRIDGE)

    def test_bind_only_owner_scoped_stock_api_and_native_probe(self):
        for name in ('BossMod.Config.Get','BossMod.Config.SetTemporary','BossMod.Config.ClearTemporary'):
            self.assertIn(name,BRIDGE)
        self.assertNotIn('BossMod.Config.Set"',BRIDGE)
        self.assertNotIn('Configuration.ClearTransient',BRIDGE)
        self.assertNotIn('Configuration.SetTransient',BRIDGE)
        self.assertIn('provider == XaiverBossModRoute.Fork',BRIDGE)
        self.assertIn('expected is not null && provider != expected',BRIDGE)
        self.assertIn('XaiverBossModRoute.Name(provider, "BossMod.Config.SetTemporary")',BRIDGE)
        self.assertIn('leaseProvider = capability.Provider;',BRIDGE)
        self.assertIn('XaiverBossModRoute.Loaded(pi, provider) == false',BRIDGE)
        self.assertIn('XaiverBossModRoute.Resolve(pi) != provider',BRIDGE)
        self.assertIn('lease.Acquire(ReadReadyEffective, SetOwn, ClearOwn)',BRIDGE)
        self.assertIn('read() != false',LEASE)
        self.assertIn('if (set(Owner) && read() == true)',LEASE)
        self.assertIn('set.InvokeFunc(owner, XaiverBmrAnimationLockLease.EnabledPath, "true")',BRIDGE)
        self.assertIn('if (!get.HasFunction || !set.HasFunction || !clear.HasFunction)',BRIDGE)
        self.assertIn('if (!bool.TryParse(get.InvokeFunc(XaiverBmrAnimationLockLease.ConflictProtectionPath)',BRIDGE)
        self.assertIn('XaiverBmrAnimationLockLease.ValidDelay',BRIDGE)
        self.assertIn('clear.InvokeFunc(owner)',BRIDGE)
        self.assertNotIn('UseAction(',BRIDGE)
        self.assertNotIn('AnimationLock =',BRIDGE)
        self.assertNotIn('HookAddress',BRIDGE)
        self.assertNotIn('unsafe',BRIDGE)

    def test_fail_closed_and_no_auto_reenable_after_conflict(self):
        self.assertIn('if (!current.Ready || current.Enabled != true)',BRIDGE)
        self.assertIn('StopOwn("BMR 來源或設定已改變',BRIDGE)
        self.assertIn('if (lease.Pending && !lease.Active)',BRIDGE)
        self.assertIn('若無法清除，請重新載入原 BMR 來源。',BRIDGE)
        self.assertIn('!ClientState.IsPvP && !Transitioning',HOST)
        self.assertIn('bmrAnimationLock.Dispose();',HOST)
        self.assertIn('NoClippy',LEASE)
        self.assertIn('XivAlexander',LEASE)
        self.assertIn('Pending = true;',LEASE)
        self.assertIn('if (clear(Owner) < 0) return false;',LEASE)

if __name__=='__main__':
    unittest.main()
