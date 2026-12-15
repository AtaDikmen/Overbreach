# Devlog 01 — The first month of Overbreach (v0.1.0)

What happens when the player building a tower also has to leave it and fight in the lane? I spent my first month of solo development building a multiplayer prototype around that question.

## From a character controller to a team match

I started with movement, a third-person camera and networked combat. Warrior, Archer and Mage gave me three ways to approach a minion wave. A Warrior could hold the front line while a Mage built up marks or an Archer lined up a shot.

Then I added a decision that belonged to the whole team. Gold went into a shared pool. Spending it on a tower upgrade meant committing resources to one position. A destroyed tower took its socket with it, so leaving a defense unattended had a lasting cost.

## A push from base

The WarLord gave players another way to influence a lane. The Golem went after towers, the Healer Drone supported allies and Caraxes brought area damage. I also added narration, hit sounds and health bars to help players follow a fight.

[Watch the original prototype](https://www.youtube.com/watch?v=Hcp-fk1c-dw) · [Browse the first-month screenshots](https://github.com/AtaDikmen/Overbreach/tree/116014ac1e5078c80a152d38a1698540d4749bb7#screenshots)

The next question was where to spend that shared gold when three lanes needed help at once.
