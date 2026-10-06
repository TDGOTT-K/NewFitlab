# Ordinary smartbomb source qualification

Effect38 follows frozen d45e7547 EveSmartbomb.Validate before the ordinary inactive gate.
It requires category7/group72/direct3421/default activation, name empWave, category1,
duration73/discharge6/range99, isOffensive=true/isAssistance=false, the five remaining
flags false, no falloff/tracking/resistance metadata, and zero modifiers (absent or empty).
Metadata rejection is SMARTBOMB_METADATA.

Attributes are checked in order73,6,99,114,116,117,118. Each definition and unit is checked
before its value: units101,114,1,113,113,113,113. Duration and radius are positive;
cost and damage are nonnegative finite. Only absent damage attributes may use a declared
definition default exactly0. No other default or fallback is admitted. Attribute rejection
is SMARTBOMB_ATTRIBUTE with original source. Project-only positive total damage or1ms
cycle limits are not added to Validate.

Success is OutsideStaticProjection, without an effect38 edge, even for an inactive source.
Application preserves state/skill/installation first-error priority, original instance/data/source
identity and ordered coverage; any failure prevents an executable plan. Unrelated declarations,
resources and heat remain on their existing graph path. Models and public APIs are unchanged.

Frozen SmartbombTests supplies1563/1547/1551/1557 on hull587 and3953 on hull621.
This adapter qualifies local sources only; damage delivery, area pulses, target count,
HP, missiles, drones, capacitor cycles and battle behavior are outside its scope.
