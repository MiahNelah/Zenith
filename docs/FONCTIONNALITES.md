# Zenith : fonctionnalités détaillées et notes de développement

*Chaque pas vers le sommet.* Anciennement « Collection Tracker ».

Suivi des collectables du jeu, en onglets : **tenues** (ensembles de la coiffeuse mirage), **armures**,
**mascottes**, **montures**, **cartes Triple Triad**, **emotes**, **coiffures**, **orchestrion**,
**cadres de portrait**, **accessoires de mode**, **accessoires de visage** (lunettes), **magies bleues**,
**bêtes** (dresseur), **hauts faits** et **titres**.

Navigation (spécifications F20 à F23) : les sections sont des onglets verticaux, à gauche.
- **Récapitulatif** : barre d'avancement globale (toutes sections cumulées), avancement par section
  (un clic ouvre la section) et par extension.
- **Liste de souhaits** (une par personnage, F22 et F25) : l'étoile à côté d'un objet non obtenu (ou
  d'un ensemble non terminé) l'ajoute ; un objet en sort automatiquement dès qu'il est obtenu.
- **Titres** (F29) : sources et patch tirés des hauts faits qui les décernent (les titres hérités sont
  donc exclus avec le contenu Legacy). Comme pour les hauts faits, le jeu ne charge les titres obtenus
  qu'à l'ouverture de sa fenêtre des titres : l'ouvrir une fois les met à jour.
- **Notification d'ensemble complété** (F27, option des tenues, désactivée par défaut) : un message
  système s'affiche localement dans le chat quand un ensemble devient complet (coiffeuse ou bahut). C'est
  la seule écriture vers le jeu (affichage local, rien n'est envoyé au serveur), vérifiée par l'analyse IL.
- **Hauts faits** (F26) : 4 001 hauts faits, avec leurs points et leur description. Le jeu ne charge les
  hauts faits accomplis qu'à l'ouverture de sa fenêtre des hauts faits : l'ouvrir une fois les met à jour
  (ils restent ensuite en cache). Les hauts faits Legacy peuvent être exclus (paramètres généraux).
- **Grouper par extension** : option de chaque section (extension déduite du patch d'origine donné par
  FFXIV Collect ; nom de l'extension tiré du jeu). Les cadres de portrait n'ont pas de patch connu.
- **Sources** : chaque catégorie peut être incluse ou exclue (deux cases distinctes).
- **Paramètres généraux** (bouton « Options… » de la barre latérale, ou fenêtre de configuration,
  spécification F24) : exclure le contenu vendu uniquement en boutique, celui obtenable uniquement lors
  d'événements saisonniers, le contenu réservé au sexe opposé, et grouper toutes les catégories par
  extension. Un objet exclu ne compte dans aucun total ; un objet obtenable autrement reste compté.

Langues (spécification F19) : l'interface suit la langue du client du jeu (japonais, anglais, allemand,
français), avec les termes officiels du jeu. Les noms viennent des données du jeu, donc de la langue du
client ; les sources FFXIV Collect sont générées dans les quatre langues (FFXIV Collect traduit peu le
japonais : les libellés manquants restent en anglais, les catégories japonaises sont traduites par le
plugin).

Accessoires, lunettes, magies bleues, bêtes (spécification F18) : 52 accessoires, 60 modèles de lunettes,
124 magies bleues (avec leur numéro), 50 bêtes.

Emotes, coiffures, orchestrion, cadres (spécification F15–F16) : 295 emotes (dont 94 de base, hors progression), 54 coiffures, 886 rouleaux,
350 cadres, état lu via `IUnlockState`. Les sources viennent de FFXIV Collect, sauf pour les cadres
(catégorie et indice d'obtention fournis par le jeu). Onglet Orchestrion : colonne « Partition abîmée »
qui indique si vous détenez (inventaire, sacoche, servants) les partitions abîmées permettant de
fabriquer un rouleau non obtenu — « Détenue » si la recette est complète, « Détenue en partie » sinon
(deux rouleaux en demandent trois) — et filtre « Manquants, partition abîmée détenue ».

Les déblocages lus sont mémorisés par personnage (`unlocks-<id>.json`, spécification F17) : le jeu ne
fournit l'état des cadres de portrait que lorsque l'éditeur de portrait est ouvert ; il suffit de
l'ouvrir une fois pour que les cadres restent ensuite comptés. Survoler une miniature affiche un aperçu
agrandi.

Mascottes, montures et cartes (spécification F12–F14) : liste complète (585 / 356 / 475), état obtenu ou
manquant lu via le service `IUnlockState` de Dalamud (lecture seule), sources d'obtention (FFXIV Collect),
recherche, filtre obtenus/manquants, filtre de sources, tri (ordre du jeu, nom, identifiant ; numéro et
étoiles pour les cartes). Les variantes d'une même mascotte (héros de la Lumière, dirigeant miniature)
sont regroupées : en débloquer une suffit.

Ensembles de tenues :

- Liste les 1088 ensembles du jeu, avec leur progression et l'état de chaque pièce : enregistrée dans
  l'ensemble, au bahut, dans la coiffeuse hors ensemble, dans un autre ensemble, inventaire/arsenal,
  sacoche de chocobo, servant, ou manquante.
- Filtres : recherche sans tenir compte de la casse ni des accents (sur l'ensemble ou ses pièces), état
  de complétion, sexe (portables / réservés au sexe opposé), sources (inclure ou exclure : Premium,
  Événement, Donjon…), tri.
- Options : pièces au bahut comptées comme acquises ou exclues ; pièces réservées au sexe opposé
  comptées ou non.
- **Lecture seule, avec deux exceptions** : le plugin ne modifie pas l'état du jeu, n'envoie aucune
  commande et ne fait aucun accès réseau. Exceptions demandées : le message de chat local (F27) et la
  fenêtre native (F28). Ces règles sont vérifiées automatiquement (voir plus bas).
- **Fenêtre native (pilote, F28)** : `/zenith native` ouvre une fenêtre du jeu construite avec
  [KamiToolKit](https://github.com/MidoriKami/KamiToolKit), en parallèle de la fenêtre habituelle, qui
  reste l'interface par défaut. Barre latérale : Récapitulatif, Liste de souhaits, Tenues
  et toutes les sections de collectables. Ensembles : liste à gauche (recherche, sexe, extension,
  options : états, tri, sources, réglages des ensembles) ; un clic sur un ensemble affiche à droite ses
  sources et la liste de ses pièces (emplacement, état, pièces non comptées grisées).
  Chaque section : recherche, état, filtre d'extension (à la place du regroupement), décompte obtenus /
  total, bandeau d'informations (personnage, hauts faits non chargés), colonnes propres
  (numéro, points, partition abîmée) et étoile de souhait ; le bouton engrenage ouvre une petite
  fenêtre d'options (tri et sens, sources à inclure ou exclure, paramètres généraux). Filtres et
  paramètres sont partagés avec la fenêtre habituelle (sauf la recherche et l'extension).
  Finitions (F30) : infobulle d'objet du jeu au survol des icônes (pièces, ensembles, et collectables
  débloqués par un objet) ; cadres de portrait sans icône ; liste de souhaits regroupable par source
  (un objet à plusieurs sources apparaît sous chacune), avec un bouton qui ouvre chaque élément dans
  son onglet.
- **Fenêtre native, filtres (F31)** : la barre d'outils ne garde que la recherche, le bouton de filtres
  (icône différente quand un filtre est actif) et la réinitialisation ; le décompte passe dans le
  bandeau. La fenêtre de filtres ne montre que ce qui concerne la section : état (ou statut pour les
  tenues), extension, tri, réglages des tenues, paramètres généraux (contenu hérité, et sexe opposé pour
  les tenues), puis les sources, chacune avec une liste Indifférent / Inclure / Exclure. Les exclusions
  « boutique » et « événements » ont disparu (le filtre par source les remplace). Étoile cliquable pour
  les souhaits ; titres sans icône, au nom du sexe du personnage.
- **Bardes et mandats (F44)** : bardes de chocobo (sources et patchs de FFXIV Collect) ; 1 757 mandats,
  avec des filtres par région, par Grande Compagnie (toutes, chacune des trois, ou aucune) et par
  niveau. Tant qu'un de ces filtres est choisi, l'en-tête donne l'avancement de la sélection.
- **Quêtes (F52, F54)** : onglet Quêtes, plus de 5 000 quêtes verrouillées, disponibles ou terminées, par
  catégorie du journal, type, région, niveau ou métier. Groupes repliables, colorés selon l'avancement
  (vert : tout est fait ; jaune : au moins une quête disponible ; rouge : aucune). Une seule ligne par quête
  à variantes ; les quêtes des autres villes de départ sont masquées. Un clic sur une quête ouvre son
  enchaînement : cinq quêtes, celle choisie au milieu, et ce qu'il reste à faire avant elle. La
  réputation requise est affichée sans être vérifiée.
- **Sources des quêtes (F55)** : épopée et peuples alliés séparés par extension, événements saisonniers à
  part (l'exclusion globale des événements s'y applique) ; une seule ligne pour les quêtes propres à
  chaque Grande Compagnie ou cité. Dans les filtres, l'épopée et les peuples alliés sont deux groupes
  repliables, chacun ayant son propre choix (F56).
- **Groupes repliables et quête de déblocage (F57)** : les groupes de la liste de souhaits et des
  recommandations se replient d'un clic ; le bouton en fin de ligne d'un donjon, défi ou raid ouvre sa quête
  de déblocage et son enchaînement (ou la dernière quête préalable quand un PNJ l'ouvre : versions sadiques, extrêmes, fatales).
- **Fiche de la quête (F58)** : sous l'enchaînement, conditions, nature, contenu débloqué, PNJ de départ,
  récompenses et expérience, en trois pages (prérequis, informations, récompenses) ; la flèche du lieu ouvre la carte du jeu sur le PNJ.
- **Butin des instances (F63)** : un clic sur un donjon, un défi ou un raid ouvre la fenêtre « Détails », par boss
  puis par coffres, avec l'état des objets suivis. Un coffre à ouvrir montre combien de ses objets sont obtenus et
  mène à son contenu. Données : `loot.json` et `supplement.json` (LuminaSupplemental), à régénérer après une
  mise à jour du jeu avec `dotnet run --project tools/Zenith.DataGen -- --loot`.
- **Provenance (F64)** : un clic sur une arme, un outil ou une armure montre toutes les façons de l'obtenir (instance,
  coffre, artisanat, échange, marchand, quête, monstre…) ; filtre « Provenance ». Un clic sur une recette montre ses
  ingrédients, avec leur quantité ; la flèche de chacun l'ouvre dans son onglet et montre sa provenance.
- **Utilisations (F69)** : la page d'un objet a deux boutons, « Sources » et « Utilisations » (recettes, atelier de
  compagnie, mandats, livraisons, collectionnables, échanges, contenu, raffinage, jardinage).
- **Détail d'une recette (F67)** : difficulté, solidité, qualité, nombre possédé, nombre réalisable avec les sacs, et
  conditions (livre, quête, habileté, contrôle, équipement, état, spécialiste), en vert ou rouge quand le jeu le dit.
- **Carte** : tout ce dont la position est connue (ALÉAS, monstres, marchands, récolte, pêche, panoramas, PNJ de quête et de mandat)
  s'ouvre sur la carte du jeu d'un clic sur sa flèche.
- **Récompenses des mandats (F66)** : un clic sur un mandat montre son PNJ, son expérience, ses gils, l'objet à livrer et
  chaque lot de récompenses possibles avec sa probabilité. « Mandat » est aussi une provenance. Données du jeu uniquement.
- **Onglets d'information (F68)** : sous un séparateur, les ALÉAS, les monstres et huit onglets d'objets sans suivi (matériaux,
  consommables, mobilier, matérias, teintures, jardinage, aéronefs et sous-marins, autres objets dont les appâts), avec
  type et provenance ; un clic ouvre la page de l'objet. Les objets désuets sont une source, exclue par défaut.
- **ALÉAS (F65)** : ceux dont un butin est connu, avec zone et niveau ; un clic montre le butin. Aucun
  suivi : le jeu ne dit pas lesquels ont été faits.
- **Donjons et raids ajoutés (F53)** : donjons à embranchements (voies trouvées), donjons sans fond (dernier
  étage connu par les hauts faits, jamais « fait »), raids de Bozja ; regroupement par type.
- **Outil de mission et réglages (F51)** : clic droit sur un donjon, défi ou raid débloqué, « Ouvrir dans
  l'outil de mission » (ouvre la fenêtre du jeu, n'inscrit à rien) ; reliques regroupées par extension ;
  réglages des recommandations dans une fenêtre ouverte par l'engrenage de leur page.
- **Défis (F50)** : défis normaux, extrêmes, irréel du moment et raids fatals, dans leur propre onglet.
  Filtres d'état des donjons, défis et raids : verrouillé, débloqué, fait ; des reliques : manquant, en
  cours, terminé (état de la ligne entière).
- **Regroupements (F49)** : par extension, état, classe ou métier, tranche de niveau, Grande Compagnie
  ou région, selon l'onglet ; ordre des onglets par défaut : équipement, contenu, puis le reste ;
  une pastille par étape de relique.
- **Donjons et raids (F45)** : verrouillé, débloqué, fait ; l'en-tête donne le nombre de contenus débloqués.
- **Barre de progression (F46)** : forme (plate par défaut, arrondie, biseautée, segmentée, fine), couleur
  de la barre et du fond, avec un aperçu encadré dans l'apparence. Les anciens styles sont retirés.
- **Réglages des onglets (F48, F239)** : Paramètres, « Catégories » : les familles à gauche, leurs onglets à droite ;
  ordre, visibilité (œil), suivi et notification de chacun. Le récapitulatif suit le même ordre.
- **Artisanat (F60)** : toutes les recettes, avec le métier, le type d'objet et le niveau. « Fabriqué » ou « À
  fabriquer » pour le carnet classique ; « Non suivi » pour les autres (livres de maître, exploration cosmique,
  objets collectionnables…), dont le jeu ne retient pas la réalisation : elles ne comptent dans aucun total.
- **Armures (F59)** : toutes les armures et tous les accessoires, avec colonne, filtre et regroupement par
  type (emplacement), métier, niveau ; une flèche mène à la tenue de la pièce. Le total global ne les compte pas.
  Catégorie « Reliques » (F61) : huit séries (Eurêka, Bozja, Croissant…), une ligne par pièce ;
  un clic ouvre la fenêtre de ses étapes.
- **Armes et outils (F47)** : deux onglets, chacun avec deux catégories : armes (ou outils) simples, et
  reliques, une ligne par métier avec la dernière étape atteinte (un clic
  ouvre la fenêtre des étapes) et son état (manquant, en cours,
  terminé). Une étape est acquise si l'objet, ou celui
  d'une étape suivante, a été possédé depuis l'installation, ou si un haut fait la prouve. Filtres par
  métier et niveau. Données : `relics.json`, régénéré avec
  `dotnet run --project tools/Zenith.DataGen -- --new`.
- **Poissons et carnet d'exploration (F43)** : onglet « Pêche » (1 518 poissons du carnet de pêche
  et 289 de la chasse sous-marine ; source : pêche à la ligne ou chasse sous-marine, lieu, niveau ;
  extension de la zone) et onglet « Carnet d'exploration » (340 panoramas, numérotés par extension
  comme dans le jeu ; filtre par région ; lieu, émote, plage horaire d'Éorzéa). Lecture : passerelle
  `GameStateReader` pour les poissons (six lectures de `PlayerState` ajoutées à la liste autorisée),
  `IUnlockState.IsAdventureComplete` de Dalamud pour les panoramas.
- **Page d'un poisson (F71)** : un clic sur un poisson ouvre trois catégories. « Méthode » : conditions (livre de
  folklore, heures, météo), appât, chaîne de pêche au vif, touche, ferrage, poissons à prendre avant. « Sources » : ses
  lieux. « Utilisations » : poissons qu'il sert à prendre, recettes, livraisons, raffinage, aquarium… Données :
  `fishing.json` (GatherBuddy), à régénérer après une mise à jour du jeu avec
  `dotnet run --project tools/Zenith.DataGen -- --fish`.
- **Listes et catégories des détails (F73)** : un clic n'importe où sur une ligne mène à sa page, la loupe est réservée à la
  carte ; le butin d'une instance a une catégorie par boss, une seule liste s'il n'y en a qu'un ; « Utilisations » n'apparaît
  que si l'objet en a ; les produits de la pêche hors du carnet sont dans l'onglet « Pêche », non suivis ; une loupe montre
  le PNJ qui donne une carte Triple Triade.
- **Monstres (F74)** : tous les noms de monstres du jeu, avec, quand les fichiers le disent, rang de chasse, carnet, zones,
  instances et butin. Ceux dont seul le nom est connu sont masqués par défaut (filtre des sources).
- **Détails épurés (F75)** : grande icône et nom en tête de fiche, rien d'« inconnu » ; les catégories vides sont grisées ; un élément sans information
  n'ouvre pas la fenêtre ; fermer la fenêtre principale ferme les autres. La fiche d'un poisson garde en tête conditions,
  méthode et lieux de pêche. Matérias et teintures sont groupées par provenance.
- **Atelier de compagnie (F76)** : statistiques des pièces d'aéronefs et de sous-marins, et recettes de l'atelier par phase.
- **Mandats et bardes (F77)** : la fiche d'un mandat sépare « Récompenses » et « Livraison » ; une barde fabricable renvoie à sa recette.
- **Matérias, teintures, pochettes (F80)** : seules les matérias et teintures qui existent encore sont listées ; un échange mène à la fiche de
  l'objet demandé ; une pochette Triple Triade dit combien de ses cartes sont obtenues.
- **Tableaux et chiffres (F83)** : les provenances et utilisations sont des tableaux avec en-têtes ; la fiche d'une pièce d'équipement commence par ses statistiques.
- **Marchands nommés (F81)** : un prix dit chez quel marchand, même quand le jeu ne dit pas où il se trouve.
- **Cartes, pêche, monstres (F78)** : étoiles, valeurs et type dessinés sur l'image des cartes ; seuls les lieux défilent en tête de la fiche d'un
  poisson ; position connue de presque tous les monstres, avec leur loupe.
- **Recyclage et éthérolyse (F72)** : deux catégories des pages d'objets et de poissons : tous les résultats
  connus, avec quantité et chance (relevés de joueurs), puis les objets qui le donnent, par métier et niveau d'objet. Données : `salvage.json`
  (LuminaSupplemental), régénéré avec `loot.json`.
- **Liste de souhaits, filtres des recommandations, libellés (F41)** : bouton « Tout supprimer » dans
  la liste de souhaits, avec confirmation ; fenêtre de filtres des recommandations (type de
  recommandation, catégorie, emplacement, progression ; non enregistrés) ; paramètres généraux
  réorganisés (Tenues, Filtres globaux, Recommandations) avec des libellés positifs (« Compter les pièces
  au bahut comme acquises », « Équipement de servant », « Pièces appartenant à des tenues ») ; styles de
  barre nommés par thème (Or, Émeraude, Classique, Jade, Mousse, Braise, Forêt). Depuis F40 : total des
  entêtes sur la première ligne, option pour masquer les barres des onglets, glyphe des recommandations
  qui font progresser, noms des servants.
- **Épopée et anti-spoil (F92, F93)** : page « Épopée » avec une barre par extension sur une ligne, puis chaque patch ;
  options « Ne pas révéler… » dans les paramètres (Général), toutes activées d'office ; avancement simulé dans le débogage.
- **Part des filtres (F95)** : avec un filtre, la barre d'un onglet montre d'une autre couleur (réglable) ce qui est listé, obtenu puis
  manquant, et le nombre d'objets listés s'affiche à gauche du total.
- **Pied des listes (F96)** : sous la liste d'un onglet, l'avancement du filtre, dans sa couleur, et le nombre d'exclus.
- **Statistiques en colonnes (F97)** : armes, outils, armures et pièces d'aéronef ou de sous-marin ; à cocher dans les paramètres de l'onglet, avec leurs tris.
- **Sources d'une tenue (F98)** : au-dessus de ses pièces, présentées comme les récompenses d'une quête ; un clic ouvre la quête, la recette ou la fiche.
- **Horaire du carnet d'exploration (F99)** : en vert quand l'heure d'Éorzéa est dans la plage.
- **En-têtes de colonnes (F100)** : un clic trie la liste (croissant, décroissant, sans tri).
- **Tri de toutes les listes (F101)** : reliques, étapes, pièces, souhaits, recommandations, récapitulatif et épopée aussi.
- **Marchands et liens exacts (F102)** : la fiche d'un PNJ (lieu, articles, prix) ; un lien ne montre que l'élément visé.
- **Rouleaux abîmés et rangement (F103)** : un rouleau abîmé suit l'état de son rouleau ; bahut et coiffeuse en colonne, en filtre et dans la fiche de l'équipement.
- **Donjons au trésor (F104)** : dans l'onglet des donjons, avec leur butin, sans état.
- **Menu des objets (F105)** : nombre possédé, lien d'objet, recettes associées, matériaux de base, mode de récolte.
- **Folioles irréelles et étapes (F106)** : les coffres d'échange mènent à leur vendeur ; un clic sur une étape de relique montre son objet.
- **Liste de souhaits (F107)** : colonnes, regroupement par toute colonne, filtres et recherche.
- **PNJ (F108)** : un onglet par rôle, lieu et fonction ; articles, quêtes et cartes dans la fiche.
- **Filtres globaux (F109)** : « Legacy », boutique, événements, genre opposé, GM ; l'infobulle du pied de liste dit ce que chacun retire.
- **Suivi global (F110)** : ne pas suivre selon la couleur de l'objet, la classe ou l'extension ; l'élément reste listé, sans compter.
- **PNJ réunis (F111)** : une ligne par personne, avec tous ses lieux ; colonnes articles, échanges, quêtes et cartes ; règles et tarif du Triple Triade.
- **Fin d'instance et retour (F112)** : récompenses de fin des instances ; bouton « Retour » dans la barre de titre des fenêtres de détail.
- **Fiche des PNJ allégée (F115)** : prix en icônes, recherche, quêtes colorées selon leur état.
- **Contenus annexes (F116)** : un onglet pour Eurêka, Bozja, le Diadème, l'île de Lunule, Azurée, Félicité insulaire et l'exploration cosmique, une fiche par zone (collections, articles, lots, récolte, quêtes, PNJ).
- **Lots et coffres (F118)** : colonne « Lots » des PNJ, et part obtenue du contenu de chaque coffre.
- **États, horaires et météo (F119)** : l'état par la couleur du nom, les horaires et la météo en vert (maintenant) ou en jaune (bientôt).
- **Sous-onglets (F120)** : appâts sous Poissons, rouleaux abîmés sous Orchestrion, « Autres objets » et « Contenus annexes » découpés.
- **Cartes des emplacements (F121)** : monstres, poissons, PNJ, objets et zones des contenus annexes, sur la carte du jeu.
- **Quêtes et tenues (F122)** : quêtes disponibles qui complètent une tenue, dans les recommandations ; sources et récompenses des cartes aux trésors.
- **Sous-catégories et cartes (F123)** : sous-onglets en retrait dans la colonne de gauche ; cartes des emplacements agrandissables à la molette.
- **Contenus annexes (F140)** : dans la partie haute de la colonne de gauche, avec leurs récompenses obtenues sur le total ; catégories repliables par un bouton rond.
- **Listes et fiches (F139)** : symbole du type des cartes, récolte des graines, nom en vert d'un contenant ou d'une carte au trésor dont tout est obtenu, monnaies cliquables dans les sources d'une tenue.
- **Tenue entière en récompense de quête (F142)** : une seule ligne, qui mène à la tenue.
- **Fiches et sources (F143)** : nom long tronqué, identifiant tant que Ctrl, Alt ou Maj est enfoncé, sources d'une tenue en tableaux avec les prix en icônes, événements permanents ou à la fin non annoncée.
- **De la coiffeuse au bahut (F144)** : dans les recommandations, ce qui peut changer de meuble, sans les doublons.
- **Quêtes qui donnent des tenues (F145)** : filtre, regroupement et colonne « Récompenses » des quêtes.
- **Renforts et salle des novices (F146)** : filtre et colonne « Renforts » des donjons et défis ; les exercices de la salle des novices.
- **Vents éthérés (F147)** : une ligne par zone ; la fiche montre les vents et les quêtes, et leur place sur la carte.
- **Objets précieux (F148)** : les souvenirs du menu du jeu, avec les onglets d'information (non suivis).
- **Bestiaire (F149)** : les pages des classes et des grandes compagnies, avec le nombre tué et la carte des monstres.
- **Retouches des fiches et des cartes (F150)** : section « Récompenses » avant les listes d'objets des instances, « ALEAs » à la place de « Lots » à Eurêka et Bozja, icône 60403 pour les personnes, numéro seul en petit et en gris, infobulles et clics dans les sources des tenues, et plus de tenues de l'autre genre dans les récompenses quand le réglage les exclut.
- **Événements obtenus (F151)** : nom vert quand toutes les récompenses de toutes les éditions sont obtenues, jaune quand certaines le sont ; pareil pour chaque année dans la fiche.
- **Rouleaux d'orchestrion (F152)** : écouter et arrêter la musique depuis la fiche. Seule exception de ce genre à la lecture seule : l'extrait que le jeu joue dans sa propre liste.
- **Recherche dans les autres langues (F153)** : un objet se trouve aussi par son nom anglais, français, allemand ou japonais.
- **Fiches dans une autre langue (F154)** : boutons J, E, D et F dans la barre de titre ; le choix n'est pas enregistré.
- **Quêtes qui ne sont plus accessibles (F155)** : une quête d'un événement terminé est dite « Plus accessible » ; une quête retirée du jeu n'est plus proposée.
- **Fiche d'une tenue (F156)** : ses pièces et ses sources s'ouvrent dans la même fenêtre que les autres fiches.
- **Changement de langue plus léger (F157)** : les noms sont lus par identifiant dans l'autre langue, sans refaire le catalogue ; une langue déjà lue revient aussitôt.
- **Table des noms (F158)** : identifiant → nom en quatre langues, construite en arrière-plan au lancement ; elle sert aux fiches et à la recherche dans les autres langues.
- **Autres langues en option (F159)** : réglage général, inactif par défaut (jusqu'à environ 150 Mo de RAM en plus) ; seuls les textes du jeu changent de langue, pas l'interface.
- **Langues plus légères (F161)** : une autre langue est lue au premier clic ou à la première recherche, plus au lancement ; chaque langue lue est gardée tant qu'une fiche est ouverte. La table des noms est rangée de façon compacte (17 Mo au lieu de 50 pour les quatre langues) et la recherche s'en sert sans copie. La mémoire est rendue quand la dernière fiche se ferme ou quand l'option est désactivée.
- **Commandes spéciales (F164)** : un onglet suivi, avec le rang de satisfaction de chaque PNJ, les points vers le rang suivant et les livraisons de la semaine ; la fiche montre ce que donne chaque rang.
- **Tribus (F165)** : un onglet suivi, avec l'emblème, le rang et la réputation de chaque tribu ; la fiche donne sa devise et ses quêtes, rang par rang.
- **Classes et métiers (F166)** : un onglet suivi, avec le niveau et l'expérience de chaque classe, job, artisan et récolteur ; la fiche donne les liens entre classes et jobs, les PNJ, les quêtes, les tenues et les actions avec leur niveau.
- **Instances (F167)** : un onglet qui liste tous les donjons, défis et raids ; leurs onglets sont rangés dessous.
- **Articles et récompenses (F168)** : les boutiques et les récompenses de quêtes des tribus, les objets demandés par les commandes spéciales et ce qu'ils rapportent, et le job de chaque cristal d'âme.
- **Onglets terminés (F169)** : le nom d'un onglet passe au vert quand tout son contenu est obtenu.
- **Monnaie et portraits des tribus (F170)** : la fiche d'une tribu dit combien tu as de sa devise, et les objets « L'Art du portrait » disent s'ils ont été utilisés.
- **Les 100 % en couleur (F171)** : les onglets terminés sont en vert dans le récapitulatif, et une barre pleine a sa propre couleur, réglable.
- **Portraits débloqués (F172)** : la fiche d'un « Art du portrait » mène à sa ligne dans l'onglet « Portraits », qui a maintenant aussi les portraits sans cadre, dont ceux des tribus.
- **Contenu des Arts du portrait (F173)** : la fiche de l'objet liste tout ce qu'il débloque (cadre, arrière-plan, décoration, éléments de carte de personnage), chaque élément a sa fiche avec son image, et ces objets ont leur sous-onglet sous « Portraits ».
- **Cartes des contenus annexes (F174)** : une grande carte illustrée par contenu, avec sa progression, ses récompenses, sa prochaine quête et ses zones.
- **Niveaux des contenus annexes (F175)** : niveau élémentaire, rangs et jobs de soutien, lus sur place puis gardés.
- **Colonnes des tenues (F176)** : source, métier, niveau, niveau d'objet et d'autres au choix, avec tri, filtres et regroupements ; niveaux et teintures de chaque pièce dans la fiche.
- **Descriptions partout (F177)** : le texte du jeu sur les fiches des objets, des poissons, des recettes et des ALEA, sur quelques lignes qui défilent.
- **Vignette des atmas (F178)** : une notification à choisir dans les paramètres, copie de celle du jeu avec ses images et son animation.
- **Fiche par la commande (F179)** : `/zenith <numéro>` ouvre la seule fiche d'un objet, d'une tenue ou d'une quête.
- **Fiche par le clic droit (F180)** : « Ouvrir la fiche » dans les menus d'objets du jeu.
- **Essayer toute une tenue (F181)** : toutes les pièces à la fois dans la fenêtre d'essayage, au clic droit sur une tenue.
- **Raids en cartes (F182)** : une carte par série avec ses combats illustrés, la progression normale et sadique et le butin manquant ; la liste reste disponible
- **Tribus et commandes spéciales en cartes (F183)** : rang, histoire illustrée, monnaie, articles manquants rang par rang ; portrait, demandes et livraisons de la semaine pour les clients
- **Raids en alliance à part (F184)** : leur propre onglet ; tribus et commandes spéciales filtrées selon qu'elles sont terminées ou non
- **Donjons et défis en cartes (F185)** : une carte par extension avec ses images, la progression par type et le butin ; filtre « À faire » / « Terminés »
- **Souhaiter depuis une fiche (F186)** : étoile à côté du nom ; les lignes « Débloque » mènent à la fiche de l'élément
- **Souhaits à acheter (F187)** : les recommandations signalent les souhaits que vos monnaies permettent d'acheter, monnaies tribales comprises
- **Donjons à embranchements et donjons sans fond (F188)** : chacun son onglet, une carte par donjon avec ses voies, ses difficultés ou ses étages, et son butin
- **Souhaits par type (F189)** : un bouton sur les cartes et les listes pour souhaiter d'un coup les montures, mascottes, cartes, tenues, etc. qui manquent
- **Événements en cartes (F192)** : une carte par événement avec ses dates, ses récompenses et l'illustration de sa quête
- **Classes et métiers en cartes (F193)** : une carte par job avec son niveau, son expérience, ses quêtes et ses tenues
- **Donjons à embranchements et sans fond en cartes compactes (F194)** : chaque carte n'a que la hauteur de ce qu'elle montre
- **Monnaies des donjons à embranchements et sans fond (F195)** : la carte et la fiche montrent aussi le contenu des sacs et ce que ces monnaies achètent, tenues comprises
- **Bestiaire en cartes (F196)** : une carte par classe ou compagnie, avec le rang en cours, les monstres qui restent à chasser et leurs zones
- **Vents éthérés en cartes (F197)** : une carte par zone ; un clic sur un vent qui manque ouvre la carte du jeu ou la quête
- **Carnet d'exploration en cartes (F198)** : une carte par zone, avec les points de vue qui manquent et ceux dont c'est l'heure
- **Voies des donjons à embranchements (F200)** : la fiche dit lesquelles sont trouvées, avec leur récit et leur illustration
- **Rail d'icônes (F202)** : huit familles à gauche, avec des icônes du jeu et leur nom en infobulle ; les onglets de la famille au-dessus de la page
- **Butin à l'entrée d'une instance (F203)** : une petite fenêtre sur le côté de l'écran, par sections, avec ce qui est possédé et une case pour le masquer
- **Cartes condensées (F204)** : une seule hauteur, quatre par fenêtre, les nombres écrits dans les barres
- **Butin des opérations sur le terrain (F205)** : la fenêtre de butin s'ouvre aussi à Eurêka, à Bozja et à l'île de Lunule
- **Boutiques du jeu (F206)** : une étoile rouge vide précède le nom de ce qui manque aux collections chez les vendeurs et échangeurs
- **Essayage onirique (F207)** : une étoile verte pleine précède les ensembles complets, une étoile rouge les autres
- **Hôtel des ventes et butin (F208)** : ce qui manque aux collections y a aussi son étoile rouge
- **Couleurs préservées (F209)** : ces symboles ne changent ni le nom ni sa couleur, qui dit la rareté
- **Souhaits (F211)** : l'étoile est jaune pour ce qui est dans la liste de souhaits
- **Récapitulatif en deux onglets (F214)** : « Par catégorie » et « Par extension », chacun sur toute la hauteur ; le dernier choisi est gardé
- **Étoiles au choix (F213)** : seule l'étoile jaune des souhaits est affichée au départ ; un réglage pour chaque couleur, dans toutes ces fenêtres
- **Outil de mission (F212)** : une étoile devant une instance dit qu'il y reste un objet souhaité (jaune) ou à collectionner (rouge)
- **Carnet d'artisanat (F215)** : les mêmes étoiles devant les recettes et leurs ingrédients
- **Barre des contenants (F216)** : la fiche d'un coffre ou d'une pochette montre d'une barre la part déjà obtenue
- **Infobulle des contenants (F217)** : au survol dans le jeu, une barre avant la description dit la part déjà obtenue ; réglable
- **Étoile dans l'infobulle (F218)** : l'étoile de l'objet survolé, devant son nom, partout dans le jeu
- **Recherche globale (F241)** : un champ dans la barre de titre cherche dans tous les onglets, par nom et par provenance (instance, vendeur, zone, monnaie)
- **Tenues épargnées par les couleurs (F242)** : ne pas suivre une couleur d'équipement laisse suivies les tenues et leurs pièces ; une case pour changer cela
- **Onglets de la recherche (F243)** : une loupe à côté de l'œil choisit les catégories et les onglets que la recherche globale consulte
- **Partager un point (F244)** : clic droit sur un repère de la carte d'une fiche pour mettre sa position dans la discussion, sans ouvrir la carte du jeu
- **Éthérites sur les cartes (F245)** : les cartes des fiches montrent les éthérites, avec leur prix ; un clic pour s'y téléporter
- **Zones sur les cartes (F246)** : l'étendue des lieux de pêche, des ALÉA et des groupes de monstres, en couleur sur les cartes des fiches
- **Taille des repères (F247)** : les icônes des cartes sont grandes sur la carte entière et rétrécissent quand on zoome
- **Fiche d'un repère (F248)** : le clic droit sur un repère d'une carte ouvre aussi la fiche du monstre, du marchand, de l'ALÉA ou de la quête
- **Marqueurs visuels (F240)** : Paramètres, « Interface » : chaque marqueur a son exemple sur sa ligne, sur un vrai objet, avec son prix et son infobulle
- **Suivi passif (F225)** : l'étoile rouge se choisit type par type (montures, mascottes, cartes…), même pour un onglet non suivi
- **Météo réelle (F226)** : dans la zone du personnage, les points de vue et les poissons du journal suivent la météo affichée par le jeu ; le journal dit la condition qui manque
- **Images des cartes (F227)** : l'image couvre toute la carte, assombrie sous les textes
- **Raccourci clavier (F229)** : une combinaison au choix ouvre ou ferme la fenêtre ; les paramètres préviennent si le jeu s'en sert déjà
- **Fiche de l'élément survolé (F255)** : le même raccourci, pressé sur un objet, une monture, une mascotte, un accessoire, des lunettes ou un sort de mage bleu dans le jeu, ou sur une ligne de Zenith, ouvre sa fiche
- **Pièce miragée (F258)** : pressé sur une pièce qui porte un mirage, le raccourci demande s'il faut ouvrir la fiche de la pièce ou celle de l'objet du mirage
- **Monture d'un joueur (F259)** : pressé sur un joueur en selle ou avec un accessoire de mode, le raccourci demande s'il faut l'examiner, ou ouvrir la fiche de sa monture ou de son accessoire
- **Seconde partie du carnet d'exploration (F260)** : les points de vue 21 à 80 d'A Realm Reborn disent s'ils sont encore fermés, avec le nombre des 20 premiers déjà vus, et ne sont ni annoncés comme faisables ni dans le journal de bord avant
- **Budget de la liste de souhaits (F261)** : le bouton « Budget » donne, devise par devise, ce qu'il faut pour acheter tous les souhaits, ce que le personnage possède et ce qui lui manque ; un clic sur une devise montre les souhaits et leurs vendeurs
- **Conditions des quêtes (F262)** : une quête n'est plus dite disponible tant qu'il manque le rang d'un client de commandes spéciales, la réputation d'une tribu, un grade de grande compagnie, une monture, une quête préalable cachée, le rang de l'île ou de la Résistance, un sort de mage bleu ou un déblocage du jeu ; sa fiche dit cette condition et où en est le personnage
- **Survol du monde (F256)** : hors combat, le raccourci ouvre aussi la fiche d'un PNJ, d'une mascotte, d'un monstre (avec sa bête du dresseur), d'un point de récolte ou d'un coffre d'instance, et la fenêtre « Examiner » d'un joueur
- **Choix du survol (F257)** : une case par type (objets, collection, listes de Zenith, PNJ, monstres, bêtes, joueurs, récolte, coffres) dans une section sous les raccourcis
- **Pas de Zenith en combat (F256)** : réglage actif par défaut, aucune fenêtre ne s'ouvre pendant un combat
- **Thèmes clairs (F233)** : les textes prennent les couleurs du thème du jeu, pour rester lisibles sur un fond clair ; les cartes ont aussi une version claire (F235)
- **Dernière page visitée (F230)** : au choix dans « Page à l'ouverture », la fenêtre se rouvre où on l'avait laissée
- **Onglets rangés (F231)** : coffres et cartes aux trésors au premier rang des objets ; jardinage, aéronefs et sous-marins avec le mobilier
- **Donjons aux trésors (F232)** : leur propre onglet parmi les instances, une carte par donjon avec le butin obtenu, sur l'écran de chargement de sa zone
- **Journal de bord (F219)** : le bouton en forme de page montre ce qui reste à faire dans la zone (vents éthérés, points de vue, quêtes, poissons, souhaits en vente) ; c'est la fenêtre du butin (F220), qui peut se masquer seule après un délai ; en haut, des rappels (F221) : servants, escouade, carte au trésor ; il s'ouvre seul quand quelque chose devient possible (F224) ; désactivé au départ, il s'active dans *Général*, partout ou hors des instances seulement (F234)
- **Déjà obtenu (F210)** : une étoile verte pleine précède ce qui est débloqué et les pochettes de cartes complètes dans ces fenêtres
- **Chargement visible (F163)** : « Chargement… » et boutons de langue inactifs pendant une lecture.
- **Zenith (F160)** : nouveau nom ; au premier lancement, les réglages, les données de chaque personnage et la place des fenêtres de Collection Tracker sont copiés, sans toucher aux anciens fichiers.
- **Mobilier et catégories repliables (F124)** : sous-catégories du mobilier, flèche pour replier, aide de la carte.
- **Fiches des collections (F127 à F129)** : montures, cartes, cadres, hauts faits, titres, mascottes, emotes, coiffures… ; échanges par PNJ, recherche dans les coffres et les devises.
- **Expéditions (F130)** : secteurs des sous-marins et des aéronefs, leur butin et ce qu'ils débloquent.
- **Événements (F131, F141)** : une ligne par événement ; la fiche liste ses éditions, et montre les quêtes et les récompenses de celle qui est choisie.
- **Liens des sources (F132)** : une source écrite mène à la page du jeu qu'elle cite.
- **Largeur des fiches (F133)** : plus étroites quand elles ont peu à dire.
- **Descriptions du jeu (F135)** : appâts, rouleaux, mandats et instances ; sources en tableau ; enchaînement des quêtes dans sa catégorie.
- **Fiches enrichies (F136)** : techniques des bêtes de dresseur, Choc des mascottes, valeurs des cartes ; descriptions qui défilent ou masquées.
- **Fiche des quêtes (F137)** : bannière, horaire et réputation gagnée.
- **Colonnes des mascottes et des bêtes (F138)** : Choc des mascottes, classe et techniques ; tri, filtre et regroupement.
- **Cartes aux trésors (F117)** : tous les emplacements possibles, sur la carte de chaque zone.
- **Dates des événements (F114)** : `FestivalPeriod.csv`, une ligne par édition (à compléter à chaque nouvel événement) ; filtre global des événements passés.
- **Lots des jeux (F113)** : Kupo de la fortune et Roue de la fortune cosmique, par rang.
- **Tri par colonne (F94)** : dans les filtres d'un onglet, le tri propose toutes ses colonnes, affichées ou non ; les lignes
  sans valeur restent à la fin.
- **Page de démarrage et notifications (F40)** : page ouverte avec la fenêtre au choix (paramètres,
  Général) ; sous-menu Notifications avec, par type (ensembles et chaque onglet), le mode (aucune,
  message dans le chat sur le canal choisi, bandeau à l'écran, notification Dalamud) et un son de chat
  (<se.1> à <se.16>) ; boutons « Tester » dans le débogage. Exception R-427 à la lecture seule,
  limitée au service `Notifier`.
- **Recommandations (F39)** : onglet « Recommandations (n) » sous la liste de souhaits. Il examine
  l'inventaire, les sacoches et les servants (pas la coiffeuse ni le bahut, qui sont des destinations) :
  objets à apprendre, pièces qui complètent une tenue, à ranger au bahut ou à la coiffeuse (avec
  « pièces possédées / total » de l'ensemble), et objets déjà obtenus à écouler (tableau des ventes,
  marchand, Grande Compagnie, sinon à jeter). Sources réglables (sacs, arsenal, équipement porté
  — ignoré par défaut —, sacoche, servants), options pour ignorer les pièces des ensembles d'équipement
  et l'équipement porté par les servants ; recherche sur une seule ligne d'entête.
- **Finitions natives (F38)** : la fenêtre des filtres suit la fenêtre principale et a un bouton
  « Réinitialiser les filtres » ; plus de double titre ; totaux en grande police ; titres de catégorie
  du jeu partout (liste de souhaits, filtres, récapitulatif, paramètres) ; choix du style des barres
  (« Or » par défaut) ; données non lues : message à la place du contenu avec un
  bouton qui ouvre la fenêtre du jeu (hauts faits, liste des titres, éditeur de portrait) ; paramètres
  en sous-menus (Général, Apparence, Débogage).
- **Finitions natives (F37)** : séparateurs verticaux visibles ; colonne des numéros prévue pour
  « 0000 ★★★★★ » ; bandeau sur deux lignes (barre pleine largeur, avertissements en jaune dessous) ;
  aperçu ouvert dès l'arrivée sur les cadres et les cartes ; avertissement tant qu'aucun cadre n'a été
  lu ; « Simuler les données non lues » dans les paramètres (débogage) ; décompte des ensembles rangés
  au bahut corrigé (plus de « 0/0 »).
- **Actions par type et progression (F36)** : clic droit « Appeler » (mascotte obtenue), « Appeler /
  Renvoyer » (monture obtenue), « Accéder aux hauts faits » (titres), dans l'exception R-98 ; aperçu des
  cartes Triple Triad ; la fenêtre d'aperçu suit le survol et reste collée à la fenêtre principale ;
  barre de progression avec « x / y » en haut de chaque onglet.
- **Finitions natives (F35)** : onglet « Triple Triad » ; numéro et étoiles dans une seule colonne,
  mesurée sur les lignes affichées ; aperçu des cadres dans une fenêtre à part (clic ou menu « Aperçu ») ;
  infobulle d'action sur les magies bleues ; ensembles et pièces sur deux lignes ; bouton rond de
  paramètres dans la barre de titre (plus d'entrée dans la barre latérale) ; ligne de séparation ;
  « Équiper » seulement sur un accessoire obtenu.
- **Finitions natives (F34)** : toute la ligne est surlignée et porte infobulle et menu d'objet ; aperçu
  des cadres dans un panneau à côté de la ligne ; étoiles des cartes dans leur propre colonne ; filtre
  par niveau de carte ; regroupement par extension dans chaque onglet de collectables ; ordre du tri en
  liste déroulante ; « Équiper » seulement si le jeu dit l'accessoire possédé.
- **Finitions natives (F33)** : infobulle et menu d'objet sur toute la zone icône + nom, partout (y compris
  pièces d'ensemble et en-tête de l'ensemble choisi) ; aperçu en grand des cadres de portrait au survol ;
  « Équiper » sur un accessoire de mode possédé, « Essayer » sur les accessoires de visage ; bouton
  engrenage dans la barre de titre ; fenêtre de filtres accolée à la fenêtre principale et refermée au
  changement de page ; réglage « Contenu 1.0 » déplacé dans « Paramètres ».
- **Menu d'objet et paramètres (F32)** : clic droit sur l'icône ou le nom d'un objet dans la fenêtre
  native : « Essayer », « Comparer », « Chercher la recette », « Copier le nom » (et « Ouvrir dans son onglet » dans la
  liste de souhaits). Ces deux premières actions ouvrent des fenêtres du jeu : c'est la troisième
  exception à la lecture seule (R-98), limitée à une seule classe et vérifiée par le scan IL. Page
  « Paramètres » (notifications, décompte du bahut). Une pièce enregistrée dans un autre ensemble compte
  comme obtenue : deux ensembles qui ne diffèrent que d'une pièce peuvent être complets ensemble.
- **Souhaits de pièces (F30)** : on souhaite désormais des pièces de tenue. Cocher un ensemble souhaite
  ses pièces manquantes ; les ensembles déjà souhaités sont convertis automatiquement en leurs pièces
  manquantes. Les noms tirés du jeu commencent par une majuscule. KamiToolKit crée ses propres éléments dans l'interface du jeu et installe ses
  propres hooks : c'est pourquoi le plugin n'est plus strictement en lecture seule.

Commandes en jeu : `/zenith` (alias `/ctracker` et `/collectiontracker`) ouvre ou ferme la fenêtre native, `/zenith config` l'ouvre sur les paramètres (aussi accessible via le bouton ⚙ de `/xlplugins`). Depuis F42, la fenêtre native est la seule fenêtre : les fenêtres ImGui sont désactivées (code conservé, `ImGuiWindows.Enabled`).

## Structure

| Projet | Rôle |
|---|---|
| `src/Zenith.Core` | Domaine pur, sans Dalamud : catalogue, résolution, progression, filtres, cache, formats JSON. |
| `src/Zenith.Plugin` | Adaptateurs Dalamud : `Game/GameStateReader` (seul accès à la mémoire du jeu), `Game/GameDataCatalog` (feuilles Excel), `Services/OwnershipTracker` (cache par personnage), `Ui/MainWindow`. |
| `tools/Zenith.DataGen` | Génère hors jeu `Resources/*-sources[.fr|.de|.ja].json` et `categories.*.json` (tous les types, quatre langues) depuis FFXIV Collect et LuminaSupplemental ; `loot.json` et `supplement.json`. |
| `tests/Zenith.Core.Tests` | Tests unitaires, de propriétés (FsCheck) et adverses du domaine. |
| `tests/Zenith.Plugin.Tests` | Preuve statique de lecture seule : analyse de l'IL de la DLL du plugin et tests de mutation. |

La spécification formelle est dans [`SPECIFICATION.md`](SPECIFICATION.md). Chaque test
référence la règle (`R-xx`) ou l'invariant (`I-xx`) qu'il vérifie via `[Trait("Spec", …)]`.

## Méthode

- TDD : pour chaque feature, la spécification, puis les tests et un stub (rouge), puis
  l'implémentation (vert).
- Les invariants de la spécification sont vérifiés par des tests de propriétés FsCheck.
- Au moins 6 tests adverses par feature (`[Trait("Category", "Adversarial")]`), de 6 à 10 selon la
  feature.
- Garantie de lecture seule (F10) : la DLL compilée du plugin est analysée à chaque exécution des
  tests. Seul `GameStateReader` peut toucher à FFXIVClientStructs, et uniquement via une liste blanche
  revue (`tests/.../Safety/PluginPolicy.cs`). Son IL ne doit contenir aucune écriture indirecte. Un
  faux lecteur délibérément fautif (`Fixtures/FaultyGateway.cs`) prouve que l'analyse détecte bien
  les violations.
- Menu d'objet (R-98) : seule la classe `Zenith.Ui.Native.ItemMenu` peut utiliser, en plus de
  la lecture, le délégué d'événement de l'interface (clic droit), « essayer », « comparer », « chercher la recette » et « équiper » un accessoire de mode (`UseAction`, type Ornament).
- Interface native (R-97) : seul l'espace de noms `Zenith.Ui.Native` peut référencer
  KamiToolKit, et ce code ne touche pas FFXIVClientStructs lui-même. Ce que KamiToolKit fait dans son
  propre assembly échappe à l'analyse.

## Compiler et tester

Prérequis : SDK .NET 10 et XIVLauncher/Dalamud installé (le SDK Dalamud trouve les assemblies dans
`%APPDATA%\XIVLauncher\addon\Hooks\dev\`).

```powershell
dotnet build Zenith.slnx
dotnet test --solution Zenith.slnx
# uniquement les tests adverses :
dotnet test --solution Zenith.slnx -- --filter-trait "Category=Adversarial"
```

## Installer en plugin de développement

1. `dotnet build src/Zenith.Plugin -c Release`
2. En jeu : `/xlsettings` → *Experimental* → *Dev Plugin Locations*, puis ajouter le chemin complet
   de `src\Zenith.Plugin\bin\Release\Zenith.dll`.
3. `/xlplugins` → *Dev Tools* → activer « Zenith », puis `/zenith`.

La coiffeuse, le bahut, la sacoche et chaque servant ne sont lisibles qu'une fois ouverts en jeu.
Le plugin garde leur dernier état connu dans un cache par personnage
(`pluginConfigs/Zenith/ownership-<contentId>.json`) et signale les sources jamais lues.

## Données des sources

`Resources/outfit-sources.json` est généré par :

```powershell
dotnet run --project tools/Zenith.DataGen
```

- [KamiToolKit](https://github.com/MidoriKami/KamiToolKit) (AGPL-3.0) : bibliothèque de la fenêtre
  native, embarquée dans le paquet du plugin. Distribuer le plugin avec elle impose une licence
  compatible avec l'AGPL-3.0.
- [LuminaSupplemental](https://github.com/Critical-Impact/LuminaSupplemental) (GPL-3.0, compatible avec
  l'AGPL-3.0) : butin des instances, extrait dans `loot.json` ; coffres, monstres et ALÉAS, extraits
  dans `supplement.json` ; recyclage et éthérolyse, dans `salvage.json` ; objets de la boutique en ligne et patch de chaque objet (datation des tenues).
- [FFXIV Online Wiki](https://ffxiv.consolegameswiki.com) : lots du Kupo de la fortune et de la Roue de la fortune
  cosmique, relevés dans `MinigamePrize.csv` et `ItemSupplementExtra.csv` ; dates des événements, dans `FestivalPeriod.csv` ;
  météo des points de vue d'A Realm Reborn, dans `VistaWeather.csv`.
- [GatherBuddy](https://github.com/Ottermandias/GatherBuddy) (Apache-2.0) : conditions et méthode de pêche de chaque
  poisson, extraites et converties dans `fishing.json`.
- [FFXIV Collect](https://ffxivcollect.com) (code sous licence MIT, « Copyright (c) 2019 Matt
  Antonelli », [dépôt](https://github.com/fae-industries/ffxiv-collect)) : catégories et libellés des
  sources et patchs de chaque collectable, obtenus par son API publique. Le site ne publie pas de
  conditions propres à ses données : le plugin le crédite ici.
