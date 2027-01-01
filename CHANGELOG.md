# Journal des versions

Le texte d'une version devient sa note de livraison sur GitHub et dans l'installateur de plugins.

## 0.8.0

- Liste de souhaits : le bouton « Budget » additionne, devise par devise, ce qu'il faut pour tout acheter, ce que vous possédez et ce qui manque ; un clic sur une devise montre les souhaits et leurs vendeurs / Wishlist: the "Budget" button adds up, currency by currency, what it takes to buy everything, what you own and what is missing; click a currency to see the wishes and their vendors
- Quêtes : d'autres conditions sont prises en compte avant de dire une quête disponible (rang de commandes spéciales, réputation, grade de grande compagnie, rang de l'île et de la Résistance, sorts de mage bleu, quêtes préalables cachées) ; la fiche les affiche avec votre avancement / Quests: more conditions are checked before a quest is shown as available (custom delivery rank, reputation, Grand Company rank, island and Resistance ranks, blue magic spells, hidden previous quests); the sheet shows them with your progress
- À savoir : le rang de l'île, celui de la Résistance et le niveau de savoir ne se lisent que sur place ; les quêtes concernées restent verrouillées tant que Zenith ne les a pas vus / Please note: the island rank, the Resistance rank and the knowledge level can only be read on the spot; the quests that need them stay locked until Zenith has seen them
- Des quêtes qui s'ouvrent pendant la précédente ne sont plus dites verrouillées / Quests that open while the previous one is under way are no longer shown as locked
- Carnet d'exploration : les points de vue 21 à 80 d'A Realm Reborn sont indiqués comme fermés, et absents du journal de bord, tant que les 20 premiers ne sont pas terminés / Sightseeing log: vistas 21 to 80 of A Realm Reborn are shown as closed, and left out of the logbook, until the first 20 are complete
- Raccourci au survol : sur une pièce miragée, il demande quel objet ouvrir ; sur un joueur en selle ou avec un accessoire de mode, il propose de l'examiner ou d'ouvrir la fiche de sa monture ou de son accessoire / Shortcut on hover: on a glamoured piece, it asks which item to open; on a player riding a mount or using a fashion accessory, it offers to examine them or to open the sheet of the mount or accessory

## 0.7.0

- Le raccourci de Zenith ouvre la fiche de ce que vous survolez : objets, montures, mascottes et autres éléments de collection dans les fenêtres du jeu, lignes et cartes de Zenith / The Zenith shortcut opens the sheet of what you hover: items, mounts, minions and other collection elements in the game's windows, lists and cards of Zenith
- Il agit aussi dans le monde : PNJ, monstres (avec la bête du dresseur correspondante), mascottes, points de récolte, coffres des instances ; sur un joueur, il ouvre la fenêtre « Examiner » du jeu / It also works in the world: NPCs, monsters (with the matching beast of the beastmaster), minions, gathering points, coffers in duties; on a player, it opens the game's "Examine" window
- Chaque type se désactive dans Paramètres > Général > Raccourci au survol / Each type can be turned off in Settings > General > Shortcut on hover
- À savoir : Zenith ne s'ouvre plus en combat ; une case permet de revenir au comportement précédent (Paramètres > Général) / Please note: Zenith no longer opens in combat; a box brings the previous behaviour back (Settings > General)
- « Activer le support multilingue » remplace « Autres langues », avec une aide / "Turn on multilingual support" replaces "Other languages", with some help
- Paramètres : « Page à l'ouverture » passe dans Interface, et les raccourcis à la fin de Général / Settings: "Page shown when opening" moves to Interface, and the shortcuts to the end of General

## 0.6.2

- Ouvrir le bahut, la coiffeuse mirage, la sacoche ou un servant n'annonce plus les pièces et les tenues qui y étaient déjà / Opening the armoire, the glamour dresser, the saddlebag or a retainer no longer announces the pieces and outfits that were already there
- Dreamfitting : ce qui est possédé, souhaité ou manquant est toujours marqué, quels que soient les réglages / Dreamfitting: what is owned, wished or missing is always marked, whatever the settings
- Couper le suivi de la progression ne coupe plus les notifications ni les recommandations / Turning progress tracking off no longer turns off the notifications and the recommendations
- Paramètres : les options de suivi et de divulgation ont des noms plus clairs, et un « ? » explique ce que coupe le suivi / Settings: the tracking and spoiler options have clearer names, and a "?" explains what turning tracking off does
- Le récapitulatif a l'icône de Zenith / The summary page has the Zenith icon

## 0.6.1

- Chargement plus fluide : les courts blocages du jeu au démarrage du plugin sont réduits / Smoother loading: the short freezes of the game when the plugin starts are reduced
- Un fichier de suivi illisible (collections, objets possédés, défis irréels, rappels, niveaux) n'est plus écrasé : il est mis de côté / An unreadable tracking file (collections, owned items, unreal trials, reminders, levels) is no longer overwritten: it is set aside
- Les nouveautés et les rappels du journal de bord attendent quelques secondes après la connexion / New unlocks and logbook reminders wait a few seconds after login

## 0.6.0

- Cartes des fiches : les éthérites sont affichées avec leur prix ; un clic vous y téléporte, sans confirmation / Maps of the sheets: aetherytes are shown with their price; a click teleports you there, without confirmation
- Cartes des fiches : un clic droit sur un point permet de le partager (<flag> s'ajoute à votre ligne de discussion, rien n'est envoyé à votre place) ou d'ouvrir sa fiche / Maps of the sheets: right-click a mark to share it (<flag> is added to your chat line, nothing is sent for you) or to open its sheet
- Cartes des fiches : l'étendue des lieux de pêche, des ALÉA et des groupes de monstres est dessinée ; celle des monstres est une estimation / Maps of the sheets: the extent of fishing holes, FATEs and groups of monsters is drawn; that of monsters is an estimate
- Cartes des fiches : les icônes sont plus grandes sur la carte entière et rétrécissent quand on zoome / Maps of the sheets: icons are larger on the whole map and shrink as you zoom in

## 0.5.0

- Recherche globale : un champ dans la barre de titre cherche dans tous les onglets, par nom, par ID d'objet ou par provenance (instance, vendeur, zone, monnaie) ; Échap annule la recherche / Global search: a field in the title bar searches every tab, by name, item ID or origin (duty, vendor, zone, currency); Escape cancels the search
- La recherche fonctionne dans toutes les langues du jeu quand leur option est active / The search works in every language of the game when that option is on
- Paramètres > Catégories : une loupe à côté de l'œil choisit les catégories et les onglets que la recherche consulte / Settings > Categories: a magnifying glass next to the eye chooses the categories and tabs that are searched
- Les filtres par couleur d'équipement ne touchent plus les tenues ni leurs pièces, qui sont donc de nouveau suivies ; une case permet de revenir au comportement précédent (Paramètres > Catégories > Équipement) / The gear colour filters no longer affect outfits and their pieces, which are tracked again; a box brings the previous behaviour back (Settings > Categories > Gear)

## 0.4.0

- Paramètres réorganisés en cinq pages : Général, Interface, Catégories, Journal de bord et Débogage / Settings rearranged in five pages: General, Interface, Categories, Logbook and Debug
- Catégories : chaque onglet se masque, se déplace, se suit et se notifie au même endroit, contenus annexes compris / Categories: hide, move, track and set the notification of each tab in one place, side contents included
- Marqueurs visuels : chaque réglage montre son effet sur un vrai objet / Visual markers: each setting shows what it does on a real item
- Défis et raids : l'illustration occupe toute la carte du combat, avec les récompenses à droite / Trials and raids: the picture fills the whole card, with the rewards on the right
- Donjons des cartes aux trésors : l'écran de chargement en fond de carte / Treasure map dungeons: the loading screen as the background of the card
- Les quêtes bleues ont leur icône bleue / Blue quests have their blue icon
- Le raccourci clavier ne fait plus rien tant que Zenith se charge / The keyboard shortcut does nothing while Zenith is loading
- À savoir, des réglages changent avec cette version : l'équipement blanc, rose, vert, bleu et violet n'est plus suivi, sauf si vous aviez modifié ces règles (Paramètres > Catégories > Équipement) ; les rappels et la progression des conteneurs au survol sont désactivés ; le journal de bord se masque après 5 s si aucun délai n'était choisi / Please note, some settings change with this version: white, pink, green, blue and purple gear is no longer tracked, unless you had changed these rules (Settings > Categories > Gear); the reminders and the progress on containers when hovering are off; the logbook hides after 5 s if no delay was chosen

## 0.3.0

- Thèmes clairs du jeu : les textes et les cartes prennent des couleurs lisibles / Light themes of the game: texts and cards now use readable colours
- Le journal de bord est désormais désactivé par défaut, fenêtre de butin comprise : pour le retrouver, cochez « Utiliser le journal de bord » dans Paramètres > Général ; il peut aussi être masqué seulement en instance / The logbook, loot window included, is now off by default: to get it back, tick "Use the logbook" in Settings > General; it can also be hidden only in duties
- Les donjons des cartes aux trésors ont leur propre onglet / The dungeons of the treasure maps have their own tab
- Onglets mieux rangés : coffres et cartes aux trésors avec les objets, jardinage et aéronefs avec le mobilier / Tidier tabs: coffers and treasure maps with the items, gardening and airships with the furnishings

## 0.2.0

- Raccourci clavier au choix pour ouvrir Zenith, dans Paramètres > Général / Choose a keyboard shortcut to open Zenith, in Settings > General
- La fenêtre peut se rouvrir sur la dernière page visitée : « Page à l'ouverture », dans Paramètres > Général / The window can reopen on the last page visited: "Page shown when opening", in Settings > General

## 0.1.0

Première version publique / First public release.

- Suivi des collections, avec les sources de chaque objet / Collections and where to get each item
- Cartes de progression : raids, donjons, contenus annexes, peuples, métiers, événements / Progress cards
- Liste de souhaits par personnage / A wishlist per character
- Journal de bord de la zone, avec rappels / A logbook of the zone, with reminders
- Étoiles dans les fenêtres du jeu, au choix / Optional stars in the windows of the game
