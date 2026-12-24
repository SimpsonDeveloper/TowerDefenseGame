# Enemies and waves

A run takes smart exploration, smart crystals and well-placed wards. Enemies are built to ask for all three.

## Kinds

| Enemy | Role | What makes it hard | Answer |
|---|---|---|---|
| Skitter | Swarm | Fast, in packs | Sapphire: frost slows them |
| Chonky | Line | A shield in front of its health | Citrine: lightning switches the shield off |
| Grasper | Brute | Armour turns away 95% of damage | Emerald: any acid on it opens the armour |
| Titan | Boss, waves 10 and 20 | 85% armour and a shield | Emerald first |

Numbers live in `assets/enemies/*.tres`. The coming-wave panel shows each kind's answer as a crystal
(`EnemyType.Weakness`), and `BalanceTests.TheNamedWeaknessIsReal` keeps that honest.

## How each part of play is asked for

- **Crystals:** each kind has a different answer, so one build does not carry a run.
- **Exploration:** the answers need different colours, and colours grow in separate patches.
- **Wards:** every kind goes for a turret whose edge is within 300px, until it touches the trail of
  wards, even on its way to that turret. From then on it walks past turrets without hitting them, unless it
  sees through the trail. So the trail has to cross the way enemies come, and best stays inside the blue line shown
  while laying wards, as far as turrets shoot. A trail they do not cross, such as one behind the turrets,
  is worth no more than none.
  Enemies hit turrets harder every wave, up to 4 times
  (`WavePlan.TurretDamageScale`): only those the trail missed ever do.

## Armour

Damage from ops is cut by the enemy's `Armour` until it carries Corrode, or the Brittle that Dissolve
leaves. Then everything lands in full. The rule is `EnemyState.DealHpDamage`; the gun's own small hit
is not affected. A plate icon over the enemy means its armour is still closed.

## Waves

`WavePlan` gives each wave a budget and a theme: rush, shields, siege or mixed. The first five bring the
kinds in one at a time. After that the themes cycle, each time bigger, and health grows every wave.
