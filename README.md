# OVERBREACH

**Third-person PvP MOBA × Tower Defense** · Unity 6 · Online multiplayer · v0.2.0

Two teams, three lanes and one shared gold supply per side. Fight alongside your minions, build towers and **destroy the enemy Nexus** before the other team breaks through to yours.

![A player reaches level 3 as the blue and red minion waves collide outside the red base](docs/images/from%20v0.2.0/lane-battle.png)

[Play on itch.io](https://atadk.itch.io/overbreach-prototype) · [How to play](#how-to-play) · [Classes](#classes) · [Perks](#perks) · [Towers](#towers) · [Reinforcements](#reinforcements) · [Controls](#controls)

## How to play

You control one hero from a third-person view. Aim attacks, dodge incoming fire and fight for space around your minion wave. Between fights, decide with your teammates where to spend gold. Upgrading a tower in **Top** might save your base, but it could also leave you short of the gold you need to send a Golem down **Mid**.

| Sign in | Choose a class |
| --- | --- |
| ![Overbreach sign-in screen beside a glowing portal](docs/images/from%20v0.2.0/login.png) | ![Necromancer selected in the main menu](docs/images/from%20v0.2.0/main-menu.png) |

1. **Prepare a loadout.** Equip up to three tower types and three special units. Your loadout determines what you can build and summon during the match.
2. **Join a lobby.** Pick a side, check your class and loadout, then ready up. The lobby leader starts the match.
3. **Fight for a lane.** Minion waves march down Top, Mid and Bottom. Stay near the action to earn bonus XP, clear the opposing wave and escort yours toward enemy towers.
4. **Manage team gold.** Both teams earn gold over time. Defeating enemy heroes, clearing minions near your heroes and destroying towers add to your team's supply. Spend it on towers, upgrades or special units.
5. **Break through.** Destroying an enemy tower permanently closes its socket. Use that opening to push the next wave into the enemy base and take down the Nexus.

![Aerial view of the three lanes connecting the blue and red bases](docs/images/from%20v0.2.0/lanes.jpg)

<details>
<summary>Explore the bases and the Guardian Mech arena</summary>

| Blue base | Red base |
| --- | --- |
| ![Blue courtyard and gate](docs/images/from%20v0.2.0/blue-base.png) | ![Red courtyard and gate](docs/images/from%20v0.2.0/red-base.png) |

The **Guardian Mech** is a neutral boss in the arena between Top and Mid. Watch for its ground slam and decide who can leave their lane to contest it.

![Guardian Mech in the arena between Top and Mid](docs/images/from%20v0.2.0/guardian.jpg)

</details>

## Classes

The lobby shows the selected hero’s passive below the class picker in English or Turkish. Hover over the portrait for skill details.

The development build has ten classes. Each has a basic attack, a secondary skill, an ultimate and a mobility skill. Your class also determines which perks you can choose as you level up.

![Player profile with the original seven classes in v0.2.0](docs/images/from%20v0.2.0/classes.png)

| Class | Fighting style and secondary skill | Ultimate |
| --- | --- | --- |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Warrior.png" width="52" alt=""><br>**Warrior** | Swing a greatsword or send a blade wave forward. Battle Rush hits each enemy you pass once. Below 40% HP, take 15% less damage. | Slam the ground to send spikes through a cone ahead of you. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Archer.png" width="52" alt=""><br>**Archer** | Three consecutive hits mark a hero for four seconds. Right-click to ricochet. Shift rolls and empowers the next arrow by 30%. | Charge a piercing arrow and line up multiple targets. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Mage.png" width="52" alt=""><br>**Mage** | Stack up to 15 runes with orbs, then detonate them. Shift leaps in your movement direction. | Rain meteors on a chosen area to punish enemies holding their ground. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Druid.png" width="52" alt=""><br>**Druid** | Every third basic hit heals a wounded ally for 48 HP. Brambles slow enemies. Leaf Storm heals the most wounded ally within 5 units for 36 HP on landing. | Grow a grove that repeatedly heals allies inside it. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Paladin.png" width="52" alt=""><br>**Paladin** | Nearby hero damage builds Faith. Guard grants allied heroes and minions armor. Shift dashes forward and shields you and nearby allies for 180 HP. | Consecration heals nearby allies and damages nearby enemies at the same time. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Necromancer.png" width="52" alt=""><br>**Necromancer** | Collect up to three minion souls. Drain life in an area. Ghost Step refreshes your oldest soul. | Spend stored souls to summon extra spirits that strike nearby enemies. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Engineer.png" width="52" alt=""><br>**Engineer** | Overclock speeds up a nearby tower. Repair towers and damage nearby enemies with a pulse. Steer your rocket jump with movement keys. | Deploy a temporary sentry that fires at nearby enemies for 14 seconds. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Assassin.png" width="52" alt=""><br>**Assassin** | Hit heroes from behind for 40% bonus damage. Shadow Step strikes from behind. Shift hides you for two seconds, though towers can still target you. | Mark a hero for five seconds. If they die, Shadow Step and Vanish refresh. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_Riftwalker.png" width="52" alt=""><br>**Riftwalker** | Fire void bolts and blink in your movement direction. Swapping with an enemy hero refreshes Blink. | Pick an intact friendly socket on the map. Allied heroes can press F at either end for 15 seconds. |
| <img src="Overbreach/Assets/Sprites/Icon/Player_DragonKnight.png" width="52" alt=""><br>**Dragon Knight** | Build fury with sword strikes and shoulder charges. Hold right click to aim and release to plant a banner. It burns enemies in a 5-unit radius for five seconds. Burn lasts one more second after leaving. | At 100 fury, become Terror Bringer for 12 seconds. Press R again to return early. Choose a new form at level 4. |

## Perks

Start each match at **level 1**. You gain **1 XP per second**, plus bonus XP when enemy minions die near you. When your team destroys an enemy tower, each teammate earns **30 XP**.

At each level-up, press **1** or **2** to pick one of two class-specific perks. Your choices stack for the rest of the match. At level 4, you have three perks. A fresh match resets your build.

| Level | Total match XP | Example choice for the Engineer |
| --- | ---: | --- |
| 2 | 120 | **Master Welder** repairs 75% more tower HP. **High Voltage** increases pulse damage by 50%. |
| 3 | 330 | **Field Service** also heals allied minions for 100 HP. **Remote Rig** adds 10 units of cast range to repair and sentry. |
| 4 | 630 | **Rapid Coil** prioritizes heroes and fires 28 shots instead of 19. **Forked Arc** hits a second enemy for 75% damage. |

<details>
<summary>Perk choices for the other nine classes</summary>

Each row shows the two options at one level.

| Class | Level | 1 | 2 |
| --- | ---: | --- | --- |
| Warrior | 2 | **Wide Swing** adds 0.6 to attack radius. | **Heavy Blade** boosts basic attack damage by 20%. |
| Warrior | 3 | **Razor Wave** boosts slash damage by 40%. | **Relentless** cuts Battle Rush's cooldown by 2 seconds. |
| Warrior | 4 | **Fault Line** adds 4 range and resets your blade wave on hit. | **Aftershock** widens the slam by 40° and resets Rush on hitting two targets. |
| Archer | 2 | **Hunter’s Arrow** boosts basic arrow damage by 20%. | **Chain Shot** adds two bounces. |
| Archer | 3 | **Long Bounce** adds 5 range per bounce. | **Momentum** reduces damage loss per bounce by 15 percentage points. |
| Archer | 4 | **Quick Draw** halves charge time and removes the movement penalty. | **Full Draw** boosts piercing arrow damage by 40% and resets Roll on an empowered shot. |
| Mage | 2 | **Ember Orb** boosts orb damage by 20%. | **Spark** adds 40% of base damage per detonation target. |
| Mage | 3 | **Overload** adds 15% of base damage per stack. | **Siphon** restores 12 HP per detonated stack, up to 120 HP. |
| Mage | 4 | **Comet Storm** adds two meteors per second and centers one strike each second. | **Far Orbit** adds 12 range and lets meteors apply the first rune. |
| Druid | 2 | **Briars** boosts bramble damage by 50%. | **Long Roots** extends bramble and grove range by 10. |
| Druid | 3 | **Regrowth** heals allies in the brambles for 70 HP. | **Sap** restores 30 HP per enemy hit, up to 150 HP. |
| Druid | 4 | **Spring Rain** adds 50% healing and resets Shift once when the grove heals another hero. | **Wild Grove** deals 35 damage to enemies per pulse. |
| Paladin | 2 | **Bulwark** increases Guard radius to 11. | **Iron Oath** raises Guard armor from 65 to 100. |
| Paladin | 3 | **Blessing** makes Guard heal each ally for 80 HP. | **Judgment** makes Guard deal 110 damage to nearby enemies. |
| Paladin | 4 | **Mercy** adds 60% healing and shields allies below 35% HP. | **Divine Wrath** doubles damage and preserves half your Faith. |
| Assassin | 2 | **Deep Cuts** raises the backstab bonus to 75%. | **Rapid Blades** adds 30% attack speed. |
| Assassin | 3 | **Shadow Recall** lets you return within three seconds. | **Silent Hunter** extends Vanish to 3.5 seconds. |
| Assassin | 4 | **Executioner** adds 50% damage against marked targets below 35% HP. Marking one below that threshold refreshes Shadow Step. | **Chain Kill** grants one extra mark when the target dies. |
| Riftwalker | 2 | **Void Power** adds 25% bolt damage. | **Void Surge** adds 30% attack speed. |
| Riftwalker | 3 | **Dimensional Reach** extends swap range to 23 units. | **Double Blink** gives two blinks per cooldown. |
| Riftwalker | 4 | **Eternal Gates** lasts 20 seconds and resets Swap on your first crossing. | **Dimensional Protection** grants each hero a 150 HP shield for four seconds on their first crossing. |
| Dragon Knight | 2 | **Fury** grants 20 fury per strike. | **Dragon Blood** adds 15% damage in both forms. |
| Dragon Knight | 3 | **Blazing Standard** increases the burning radius to 7 units. | **Ancient Power** extends transformation to 16 seconds. |
| Dragon Knight | 4 | **Soul Eater** fires ranged fireballs, sweeps enemies away and steals life. | **Nightmare** gains 250 HP and 40 armor, fights with claws, charges and leaps. |
| Necromancer | 2 | **Soul Hunter** extends soul collection range to 35. | **Lasting Grief** extends soul lifetime from 30 to 60 seconds. |
| Necromancer | 3 | **Blood Pact** doubles Drain healing. | **Hex** boosts Drain area damage by 60%. |
| Necromancer | 4 | **Twin Ghosts** summons two spirits plus one per soul and preserves one collected soul. | **Wrathful Souls** adds 40% spirit damage. Each spirit heals you on its first hit. |

</details>

## Towers

Choose three of the five tower types for your loadout. Each tower has three levels. The prices below show the gold spent at each step.

| Tower | How it works | Build | Level 2 | Level 3 |
| --- | --- | ---: | ---: | ---: |
| <img src="Overbreach/Assets/Sprites/Icon/Icon_Twr_Scorch.png" width="52" alt=""><br>**Scorch** | Fires heavy single-target fireballs. Use it where you need to take down one enemy quickly. | 400 | 800 | 1,500 |
| <img src="Overbreach/Assets/Sprites/Icon/Icon_Twr_Tesla.png" width="52" alt=""><br>**Tesla** | Chains lightning from the first target to nearby enemies. Place it where waves bunch up. | 450 | 850 | 1,600 |
| <img src="Overbreach/Assets/Sprites/Icon/Icon_Twr_Cryo.png" width="52" alt=""><br>**Cryo** | Slows movement and attacks around the impact point. Pair it with a damage tower to keep enemies in range. | 400 | 800 | 1,500 |
| <img src="Overbreach/Assets/Sprites/Icon/Icon_Twr_Hawk.png" width="52" alt=""><br>**Hawk** | Pierces enemies in a straight line. A clear shot down a lane can hit several minions at once. | 400 | 800 | 1,500 |
| <img src="Overbreach/Assets/Sprites/Icon/Icon_Twr_Prism.png" width="52" alt=""><br>**Prism** | Focuses a beam on one target. Damage builds over time and resets when the beam switches targets. | 500 | 900 | 1,650 |

| Build on a socket | Upgrade a tower |
| --- | --- |
| ![Build menu showing the three equipped towers](docs/images/from%20v0.2.0/build-tower.png) | ![Tesla upgrade costs and stat changes](docs/images/from%20v0.2.0/upgrade-tower.png) |

**Sell or defend?** Selling a full-health tower returns half the gold invested and frees its socket. Damaged towers return less. If the enemy destroys the tower, you lose the socket for the rest of the match.

## Reinforcements

Visit the **WarLord** at your base to summon a special unit. Choose Top, Mid or Bottom, then dispatch the unit immediately or send it with the next wave. A queued order spends team gold as soon as you place it.

| Loadout | WarLord orders |
| --- | --- |
| ![Loadout with three towers and three special units equipped](docs/images/from%20v0.2.0/loadout.png) | ![WarLord menu with a Golem assigned to Mid](docs/images/from%20v0.2.0/reinforcements.png) |

| Unit | When to send it |
| --- | --- |
| <img src="Overbreach/Assets/Sprites/Icon/Minion_Golem.png" width="52" alt=""><br>**Golem** | Send it ahead of a siege. It ignores enemy units and heads straight for towers. |
| <img src="Overbreach/Assets/Sprites/Icon/Minion_HealerDrone.png" width="52" alt=""><br>**Healer Drone** | Send it with a large wave. It follows an ally and periodically heals nearby friendly units. |
| <img src="Overbreach/Assets/Sprites/Icon/Minion_Caraxes.png" width="52" alt=""><br>**Caraxes** | Send this dragon into a crowded lane to hit groups of enemies with fire breath. |

## Match results

The match ends when a Nexus falls. The results screen shows your combat stats, team gold, profile XP and NX rewards. Profile progress carries over between matches. Your next hero starts at level 1 with a fresh set of perk choices.

![Victory screen showing combat statistics, team gold and profile rewards](docs/images/from%20v0.2.0/victory.png)

## Controls

| Default input | Action |
| --- | --- |
| W A S D | Move |
| Left mouse button | Basic attack |
| Right mouse button | Secondary skill |
| R | Ultimate |
| Shift | Mobility skill |
| F | Travel through a friendly Riftwalker gate |
| Hold E | Interact with a socket, tower or the WarLord |
| 1 / 2 | Choose a perk |

## Project

Overbreach is a multiplayer prototype built in **Unity 6** with **C#**. It uses Normcore for real-time multiplayer, PlayFab for player accounts and progression, VContainer for dependency injection and UniTask for asynchronous tasks. The interface supports English and Turkish.

[Itch.io](https://atadk.itch.io/overbreach-prototype) · [LinkedIn](https://www.linkedin.com/in/ata-dikmen/) · [YouTube](https://www.youtube.com/@atadikmengameportfolio)
