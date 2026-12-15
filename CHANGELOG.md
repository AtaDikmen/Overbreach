# Overbreach changelog

## v0.2.0 — Three Lanes, Five Towers (2026-12-15)

[Review the 27 gameplay and project commits](https://github.com/AtaDikmen/Overbreach/compare/465a5ba...5c20b02)

### Battlefield

- Rebuilt the map around three lanes, redesigned both bases and added a map introduction.
- Added a neutral Guardian Mech and an arena between Top and Mid.
- Added lane selection for WarLord reinforcements. Revised minion AI, balance, performance, sound and visual feedback.

### Towers

- Replaced the A/B prototypes with Scorch and Tesla. Added Cryo, Hawk and Prism in subsequent iterations.
- Added tower models, icons, prefabs and effects. Updated tower performance and introduced damage types.
- Assigned explicit tower types to remove the dependency on Inspector ordering. Migrated tower IDs to the `twr_` prefix.

### Players and progression

- Added four playable classes, bringing the roster to seven. Druid heals allies with a grove, Paladin guards the team, Necromancer collects souls and summons spirits, and Engineer repairs towers and heals minions.

- Added profiles, owned content, configurable loadouts and in-match access to loadout data.
- Added match perks and redesigned the results screen with XP and NX rewards.
- Updated Warrior, Archer and Mage models, animations, aiming and ability sounds.

### Interface and project

- Reworked the lobby, player entries, loadout screen and HUD. Improved damage and level-up feedback.
- Added video and controller settings and revised camera controls.
- Updated Normcore and moved to Unity 6000.6.8f1. Centralized content in GameContentRegistry and separated editor code into Overbreach.Editor.

## v0.1.0 — Initial Prototype

[First-month source snapshot](https://github.com/AtaDikmen/Overbreach/tree/116014ac1e5078c80a152d38a1698540d4749bb7) · [Gameplay video](https://www.youtube.com/watch?v=Hcp-fk1c-dw)

- Introduced real-time team matches with Warrior, Archer and Mage, each with class abilities and a dash.
- Added minion waves, Nexus defense, tower construction and upgrades, shared gold and resource capture.
- Added WarLord summons including the Golem, Healer Drone and Caraxes.
- Integrated PlayFab, English and Turkish localization, lobby UI, combat feedback and narration.
