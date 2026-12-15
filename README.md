<p align="center">
  <img src="https://img.shields.io/badge/Unity-6-black?style=for-the-badge&logo=unity&logoColor=white" />
  <img src="https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white" />
  <img src="https://img.shields.io/badge/Normcore-Multiplayer-blue?style=for-the-badge" />
  <img src="https://img.shields.io/badge/VContainer-DI-purple?style=for-the-badge" />
  <img src="https://img.shields.io/badge/UniTask-Async-orange?style=for-the-badge" />
  <img src="https://img.shields.io/badge/PlayFab-Backend-red?style=for-the-badge" />
</p>

# 🛡️ OVERBREACH

<p align="center">
  <b>A 3rd Person Action Tower Defense & PvP MOBA Prototype built in Unity.</b>
</p>

---

## Development timeline

| Milestone | What changed | Explore |
| --- | --- | --- |
| **v0.2.0 · Three Lanes, Five Towers** | Three lanes, five tower types, match perks and the Guardian Mech | [Changelog](CHANGELOG.md) · [Development journal](docs/devlogs/02-three-lanes.md) |
| **v0.1.0 · First month** | Playable multiplayer prototype with three classes, tower sockets and a shared economy | [Original README](https://github.com/AtaDikmen/Overbreach/tree/116014ac1e5078c80a152d38a1698540d4749bb7) · [First month](docs/devlogs/01-first-month.md) |

[Download on itch.io](https://atadk.itch.io/overbreach-prototype) · [GitHub releases](https://github.com/AtaDikmen/Overbreach/releases)

### From the first prototype to v0.2.0

| First month · v0.1.0 | Three lanes · v0.2.0 |
| --- | --- |
| ![First prototype](https://github.com/user-attachments/assets/87143cb3-4d6e-48bb-b225-8649399e1c65) | ![Three lanes connecting the two bases](docs/images/lanes.jpg) |

| Scorch | Tesla | Cryo | Hawk | Prism |
| --- | --- | --- | --- | --- |
| ![Scorch](Overbreach/Assets/Sprites/Icon/Icon_Twr_Scorch.png) | ![Tesla](Overbreach/Assets/Sprites/Icon/Icon_Twr_Tesla.png) | ![Cryo](Overbreach/Assets/Sprites/Icon/Icon_Twr_Cryo.png) | ![Hawk](Overbreach/Assets/Sprites/Icon/Icon_Twr_Hawk.png) | ![Prism](Overbreach/Assets/Sprites/Icon/Icon_Twr_Prism.png) |

![Guardian Mech in the arena between Top and Mid](docs/images/guardian.jpg)

*The v0.2.0 map and Guardian Mech are Unity editor previews. [See the original screenshot gallery](#screenshots).*

## 📌 Contents

* [Overview](#overview)
* [Key Features](#key-features)
* [Playable Classes](#playable-classes)
* [Core Gameplay & Mechanics](#core-gameplay--mechanics)
* [Technical Architecture](#technical-architecture--tech-stack)
* [WarLord & Units](#the-warlord--special-units)
* [Controls](#controls)
* [Screenshots](#screenshots)
* [Roadmap](#roadmap)
* [Known Issues](#known-issues--limitations)
* [Contact](#contact--links)

---

## <a id="gameplay-preview"></a>🎬 Gameplay Preview
This video captures the first month of solo development (v0.1.0). The screenshots below also show that original build.

📺 [Watch Gameplay](https://www.youtube.com/watch?v=Hcp-fk1c-dw)

---

## <a id="overview"></a>🎮 Overview

**OVERBREACH** is a hybrid of 3rd Person Action Tower Defense and PvP MOBA. Two teams (Red and Blue) fight in a lane battle to push through enemy defenses and destroy their main base (Nexus).

---

## <a id="key-features"></a>✨ Key Features

* ⚔️ Hybrid Gameplay (Action + Tower Defense + MOBA)
* 🌐 Real-time Multiplayer (Normcore)
* 🏗️ Build / Upgrade / Destroy Tower System
* 🧠 Lane-based flow with continuously spawning minion waves
* 🎯 Ability-based Combat System

---

## <a id="playable-classes"></a>🛡️ Playable Classes

Overbreach now has **seven classes**. Druid, Paladin, Necromancer and Engineer join the original Warrior, Archer and Mage in v0.2.0.

| New class | How they help in a lane |
| --- | --- |
| **Druid** | Attacks with thorns and creates a grove that heals allies and damages enemies. |
| **Paladin** | Protects nearby allies with armor and healing. |
| **Necromancer** | Collects souls, curses enemies and summons spirits. |
| **Engineer** | Repairs friendly towers and heals minions to keep a push going. |

### Original classes

**Warrior**

* High durability, front-line fighter
* Slash attack & cone spike ultimate
* Mobility: Dash

**Archer**

* Long-range attacker
* Bouncing arrow & piercing ultimate
* Mobility: Dash

**Mage**

* Stack-based damage system
* Burst detonation mechanic
* Meteor AoE ultimate
* Mobility: Dash

---

## <a id="core-gameplay--mechanics"></a>🕹️ Core Gameplay & Mechanics

* **Three lanes:** Send WarLord reinforcements to Top, Mid or Bottom.
* **Neutral objective:** Contest the Guardian Mech between Top and Mid.
* **Progression:** Configure a loadout, choose perks during a match and earn XP and NX at the end.
* **Tower Defense:** Build, upgrade or demolish towers on sockets
* **Permanent Loss:** Destroyed towers disable sockets permanently
* **Team Economy:** Shared gold system
* **Resource Points:** Capture zones for passive income

---

### Tower choices

| Tower | What it does |
| --- | --- |
| Scorch | Explodes on impact to cover a group. |
| Tesla | Chains lightning between nearby enemies. |
| Cryo | Spreads an ice effect around its target. |
| Hawk | Fires a piercing shot through aligned enemies. |
| Prism | Focuses a continuous beam on a target. |

## <a id="the-warlord--special-units"></a>🐉 The WarLord & Special Units

Each team has a WarLord in base:

* **Golem:** Tank unit, targets towers
* **Healer Drone:** Supports allies with healing
* **Caraxes:** Dragon with AoE fire damage

---

## <a id="technical-architecture--tech-stack"></a>⚙️ Technical Architecture & Tech Stack

* **Engine:** Unity 6
* **Networking:** Normcore (Realtime sync)
* **Dependency Injection:** VContainer
* **Async:** UniTask (GC-free async flow)
* **Backend:** PlayFab
* **Localization:** Unity Localization (EN/TR)

---

## <a id="controls"></a>⌨️ Controls

* **Left Click:** Basic Attack
* **Right Click:** Secondary Skill
* **R:** Ultimate
* **Shift:** Dash
* **E:** Interact

---

## <a id="roadmap"></a>🗺️ Roadmap

* [x] Core Combat System
* [x] Multiplayer Sync
* [x] Tower System
* [x] Basic UI
* [x] Basic Minion AI and AI Combat
* [x] Player Data and Version Control
* [x] Perk / Level System
* [ ] Matchmaking
* [ ] Advanced UI/UX Polish
* [ ] Sound & VFX Improvements

---

## <a id="known-issues--limitations"></a>⚠️ Known Issues / Limitations

* Multiplayer edge-case sync issues may occur
* No matchmaking system yet
* Game balance is not finalized
* AI units may get stuck in place

---

## <a id="screenshots"></a>📸 Screenshots — v0.1.0 archive

<p align="center">
  <img width="1575" height="885" alt="image" src="https://github.com/user-attachments/assets/87143cb3-4d6e-48bb-b225-8649399e1c65" />
  
  <img width="1580" height="883" alt="image" src="https://github.com/user-attachments/assets/1e20d13d-eb37-4019-a0ab-cad04870bb31" />

  <img width="1579" height="883" alt="image" src="https://github.com/user-attachments/assets/bec970b7-3dcf-4968-84c4-c7be525b7c08" />

  <img width="1581" height="880" alt="image" src="https://github.com/user-attachments/assets/4ccf0432-a1d1-4248-a3c5-8c5aa13488c6" />

  <img width="1575" height="883" alt="image" src="https://github.com/user-attachments/assets/6351fbb3-de58-4ce5-9cdd-e6c4a97ec7fb" />

  <img width="1577" height="885" alt="image" src="https://github.com/user-attachments/assets/1a5f89c6-9e00-4b72-bf7d-732200e733c3" />

  <img width="1577" height="881" alt="image" src="https://github.com/user-attachments/assets/c34a5fb5-4d4d-4dc3-8fe9-9dcc98edb659" />


</p>

---

## <a id="contact--links"></a>📬 Contact & Links

* [LinkedIn](https://www.linkedin.com/in/ata-dikmen/)
* [Itch.io](https://atadk.itch.io/overbreach-prototype)
* [Youtube](https://www.youtube.com/@atadikmengameportfolio)
