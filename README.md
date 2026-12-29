<p align="center"><img src="images/icon.png" width="128" alt="Zenith"></p>

# Zenith

*Every step to the top. Chaque pas vers le sommet.*

A [Dalamud](https://github.com/goatcorp/Dalamud) plugin for FINAL FANTASY XIV that tracks your collections and tells you where to get what is missing. Interface in English, French, German and Japanese.

[English](#english) · [Français](#français)

## English

### Install

Zenith needs the game to be started with [XIVLauncher](https://goatcorp.github.io/).

1. In game, type `/xlsettings` and open the *Experimental* tab.
2. Under *Custom Plugin Repositories*, add this address, click **+**, then save:

   ```
   https://github.com/MiahNelah/Zenith/releases/latest/download/repo.json
   ```

3. Type `/xlplugins`, search for **Zenith** and install it.
4. Type `/zenith` to open it. Updates then arrive like those of any other plugin.

### What it does

- **Collections**: outfits, armour, mounts, minions, Triple Triad cards, emotes, hairstyles, orchestrion rolls, portraits, achievements, fish, vistas and more, each with its sources.
- **Progress cards** for raids, dungeons, field operations, tribes, jobs and events.
- **Wishlist**, one per character.
- **Logbook**: what is left to do in the zone or the duty, with reminders.
- **Stars in the windows of the game** (optional): wished, missing or already obtained.

### Good to know

- The game only gives some information once its window has been opened: open your glamour dresser, armoire, retainers, achievements and portraits once, and Zenith remembers them.
- Zenith makes no Internet connection. It never acts by itself in the game: only your clicks do, such as trying on an item or using an emote.
- Dalamud plugins are not supported by SQUARE ENIX, and the Dalamud team does not support plugins from custom repositories. Report problems [here](https://github.com/MiahNelah/Zenith/issues).

## Français

### Installer

Zenith demande de lancer le jeu avec [XIVLauncher](https://goatcorp.github.io/).

1. En jeu, tape `/xlsettings` et ouvre l'onglet *Experimental*.
2. Sous *Custom Plugin Repositories*, ajoute cette adresse, clique sur **+**, puis enregistre :

   ```
   https://github.com/MiahNelah/Zenith/releases/latest/download/repo.json
   ```

3. Tape `/xlplugins`, cherche **Zenith** et installe-le.
4. Tape `/zenith` pour l'ouvrir. Les mises à jour arrivent ensuite comme pour les autres plugins.

### Ce qu'il fait

- **Collections** : tenues, armures, montures, mascottes, cartes Triple Triad, emotes, coiffures, partitions, portraits, hauts faits, poissons, points de vue et plus, avec leurs sources.
- **Cartes de progression** pour les raids, donjons, opérations sur le terrain, peuples, métiers et événements.
- **Liste de souhaits**, une par personnage.
- **Journal de bord** : ce qui reste à faire dans la zone ou l'instance, avec des rappels.
- **Étoiles dans les fenêtres du jeu** (au choix) : souhaité, manquant ou déjà obtenu.

### Bon à savoir

- Le jeu ne donne certaines informations qu'après l'ouverture de leur fenêtre : ouvre une fois la coiffeuse mirage, le bahut, les servants, les hauts faits et les portraits, et Zenith s'en souvient.
- Zenith ne se connecte pas à Internet. Il n'agit jamais seul dans le jeu : seuls tes clics le font, pour essayer un objet ou jouer une emote par exemple.
- Les plugins Dalamud ne sont pas pris en charge par SQUARE ENIX, et l'équipe de Dalamud n'aide pas pour les dépôts personnalisés. Signale un problème [ici](https://github.com/MiahNelah/Zenith/issues).

## Development

Requires the .NET 10 SDK and Dalamud (installed by XIVLauncher).

```powershell
dotnet build Zenith.slnx
dotnet test --solution Zenith.slnx
git config core.hooksPath .githooks   # once: checks the server calls before each commit
```

Details, in French: [features and development notes](docs/FONCTIONNALITES.md), [specification](docs/SPECIFICATION.md), [check of the server calls](docs/APPELS_SERVEUR.md), [how to release a version](docs/LIVRAISON.md).

## Licence

[AGPL-3.0](LICENSE). Works and data of others: [third-party notices](THIRD-PARTY-NOTICES.md).

FINAL FANTASY XIV © SQUARE ENIX. Zenith is not affiliated with SQUARE ENIX.
