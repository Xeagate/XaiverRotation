import csv,sys
# Full pinned file is externally provided; do not store or redistribute the game table.
fields=['#','Name','ClassJob','ClassJobCategory','UnlockLink','ActionCategory','ClassJobLevel','IsPvP','IsRoleAction','AffectsPosition','IsPlayerAction','CanTargetSelf','CanTargetHostile','CanTargetParty','CanTargetAlliance','CanTargetAlly','TargetArea','Cast100ms','CastType','Range','EffectRange','CooldownGroup','AdditionalCooldownGroup','MaxCharges']
with open(sys.argv[1]) as f:
 for r in csv.DictReader(f):
  if r['Name'] and r['IsPvP']=='False' and int(r['ActionCategory']) in (2,3): print('\t'.join(r[k].replace('\t',' ').replace('\n',' ') for k in fields))
