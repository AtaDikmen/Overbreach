# Devlog 02 — Three lanes, five towers and a neutral boss (v0.2.0)

In the first prototype, a tower socket asked a simple question. Do we spend gold here? With five tower types and three lanes, the shape of the next wave matters too.

## From Tower A and Tower B to five choices

I replaced the two prototype towers with **Scorch** and **Tesla**. Scorch explodes on impact. Tesla jumps between nearby enemies. Then I added **Cryo** to spread an ice effect and **Hawk** to pierce enemies in a line. **Prism** came last, with a sustained beam.

That changes how I look at a lane. A bend where minions bunch up is a good place to try Scorch. On a straight stretch, I want to see how many of those same minions Hawk can hit in one shot.

## Which lane gets help?

![The new three-lane battlefield in Unity](../images/lanes.jpg)

I rebuilt the map with three lanes and redesigned both bases. You can now send WarLord reinforcements to a specific lane. Between Top and Mid, the Guardian Mech has its own arena. Going there means leaving a lane with one fewer player.

## Before, during and after a match

![Guardian Mech arena preview in Unity](../images/guardian.jpg)

Your profile shows what you own. You can set up a loadout before joining a match, choose perks as you level up and see XP and NX on the results screen. I also rebuilt the HUD and updated the three classes' visuals, aiming, animations and ability sounds.

I'm especially interested in two things during playtests. Where do you place your first tower, and what makes you leave your lane for the Guardian?
