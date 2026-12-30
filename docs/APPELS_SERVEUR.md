# Contrôle des appels au serveur

Zenith ne doit jamais envoyer quelque chose au serveur sans un clic ou un appui de touche du joueur. Trois contrôles le vérifient :

| Contrôle | Quand | Sur quoi |
|---|---|---|
| `tools/check_server_calls.py` | avant chaque commit et chaque fusion, puis sur GitHub | le code source de `src/` |
| `tests/Zenith.Plugin.Tests/Safety` | à chaque lancement des tests, puis sur GitHub | le plugin compilé |
| Relecture | quand l'un des deux refuse | le changement |

## Installer le contrôle avant commit

Une fois par copie du dépôt, avec Python 3.9 ou plus :

```powershell
git config core.hooksPath .githooks
```

## Ce que le script refuse

- **Les méthodes connues** pour envoyer une commande, un paquet ou une demande, agir dans une fenêtre du jeu, déplacer un objet, voyager, changer de cible, faire agir un autre plugin, ou détourner une fonction du jeu.
- **Les classes** du réseau, celles du jeu comme celles de .NET.
- **Les classes du jeu** hors des six fichiers prévus pour elles.
- **Tout appel inconnu** à une structure du jeu, même absent de la liste : une nouvelle méthode de Dalamud est donc refusée tant qu'elle n'a pas été relue.

`python tools/check_server_calls.py --list` affiche toute la liste.

## Ce qui est permis

Les appels relus sont dans `REVIEWED`, avec leur fichier, leur nombre et leur raison. Six seulement atteignent le serveur, tous dans `ItemMenu.cs`. Cinq après un clic : équiper un accessoire, appeler une mascotte, appeler une monture, jouer une emote, se téléporter à une éthérite. Un après un appui sur le raccourci au survol d'un joueur : examiner ce joueur, une demande par appui, jamais en combat ni en JcJ.
Des fenêtres du jeu que Zenith ouvre, comme celles des hauts faits et des titres, demandent elles-mêmes leurs données au serveur, comme quand le joueur les ouvre.

En ajouter un est un choix à faire relire : vérifier ce que la méthode fait dans le jeu, l'ajouter à `REVIEWED`, puis à `PluginPolicy.cs` pour le plugin compilé.

Du service de ciblage de Dalamud, une seule lecture est permise, dans `WorldHover.cs` : ce qui est sous la souris. La cible du joueur n'est ni lue ni changée.

## Limites

- `git commit --no-verify` passe outre le contrôle local ; GitHub refait la vérification après l'envoi et avant toute publication.
- L'intérieur de KamiToolKit n'est pas analysé.
- Le script lit du texte : il ne voit pas qu'un appel permis est lancé sans clic. Cela reste à relire.
