# Zenith — Spécification formelle : ensembles de tenues

Ce document est la référence normative du module « ensembles de tenues ».
Chaque règle porte un identifiant (`R-xx`) ou un invariant (`I-xx`) repris
dans le nom ou les attributs des tests qui la vérifient
(`[Trait("Spec", "R-xx")]`).

Méthode : TDD (rouge → vert → refactor). Les invariants sont vérifiés
par des tests de propriétés (FsCheck), et chaque *feature* compte au moins
6 tests adverses, marqués `[Trait("Category", "Adversarial")]`.

## 0. Principe de non-interaction (P-0)

> Le mod **lit** l'état du jeu et ne le **modifie jamais**, sauf les
> exceptions demandées par l'utilisateur : R-96 (message local) et R-97
> (interface native KamiToolKit).

- P-0.1 Le code du mod ne référence aucun membre de FFXIVClientStructs
  hors d'une liste blanche de membres en lecture seule (voir F10).
- P-0.2 Le mod n'installe aucun hook et ne résout aucune signature
  (`IGameInteropProvider` et `ISigScanner` sont interdits).
- P-0.3 Le mod n'émet aucune commande de jeu (pas de `ProcessCommand`,
  pas d'envoi de chat).
- P-0.4 Le mod ne fait aucun accès réseau. Les métadonnées de sources
  sont générées hors jeu (outil `DataGen`) et embarquées.

Limite assumée : un appel par pointeur brut (`calli`) vers une adresse
calculée à la main échappe à l'analyse statique. La règle P-0.2 interdit
justement les moyens d'obtenir de telles adresses.

## 1. Domaine

Notations : `ℕ` désigne les entiers non signés 32 bits ; `Slot` est
l'ensemble ordonné des 11 emplacements
`{MainHand, OffHand, Head, Body, Hands, Legs, Feet, Earrings, Necklace, Bracelets, Ring}`.
L'indice d'un emplacement est son rang (0 à 10). Il correspond à l'ordre
des colonnes de la feuille `MirageStoreSetItem` et au paramètre `slot`
de `MirageManager.IsSetSlotUnlocked`.

```
Gender            ::= Male | Female
GenderRestriction ::= Unisex | MaleOnly | FemaleOnly
Piece             ::= ⟨itemId: ℕ⁺, name: String, slot: Slot, restriction: GenderRestriction⟩
OutfitSet         ::= ⟨setId: ℕ⁺, name: String, pieces: Seq Piece⟩
SlotMask          ::= sous-ensemble de Slot (bitfield sur 11 bits)
```

## F1. Construction du catalogue

Entrées : une suite de lignes brutes `⟨setId, items[0..10]⟩` et une fonction
partielle `lookup : ℕ ⇀ ItemInfo`, avec
`ItemInfo ::= ⟨id, name, equippable: Bool, male: Bool, female: Bool⟩`.

- R-01 Une ligne avec `setId = 0` est ignorée.
- R-02 Une ligne dont le tableau d'objets n'a pas exactement 11 cases est
  rejetée (`ArgumentException`).
- R-03 Une case vaut une pièce si et seulement si `items[i] ≠ 0`,
  `lookup(items[i])` est défini et l'objet est équipable. Les autres cases
  sont ignorées (exemple : la ligne 0 du jeu contient « Gil »).
- R-04 Si le même objet apparaît dans plusieurs cases d'une ligne, seule
  la première occurrence est conservée.
- R-05 Un ensemble sans aucune pièce valide est ignoré.
- R-06 Le nom de l'ensemble est `lookup(setId).name` s'il est défini et non
  vide, sinon `"#" + setId`.
- R-07 La restriction d'une pièce se déduit des drapeaux :
  `male ∧ ¬female → MaleOnly`, `female ∧ ¬male → FemaleOnly`, sinon `Unisex`.
- R-08 Si deux lignes ont le même `setId`, seule la première est conservée.

Invariants du catalogue `C` produit :
- I-01 `∀ s ∈ C : s.setId ≠ 0 ∧ |s.pieces| ≥ 1`
- I-02 `∀ s ∈ C :` les emplacements des pièces sont strictement croissants
  (donc deux à deux distincts).
- I-03 `∀ s ∈ C :` les `itemId` des pièces sont deux à deux distincts.
- I-04 Les `setId` de `C` sont uniques, et `C` est trié par `setId` croissant.
- I-05 La construction est déterministe : la même entrée donne la même sortie.

## F2. Normalisation des identifiants d'objets

`normalize : ℕ → ℕ`
```
normalize(x) = x − 1 000 000   si 1 000 000 ≤ x < 1 500 000   (HQ)
             = x −   500 000   si   500 000 ≤ x < 1 000 000   (collectionnable)
             = x               sinon                          (NQ, vide, objet-clé ≥ 2 000 000)
```
Note : une première version prenait `[1 000 000, 2 000 000)` pour la plage
HQ, ce qui violait I-10 (`1 600 000 → 600 000 → 100 000`). Les identifiants
réels d'objets restent bien en dessous de 500 000, donc la plage
`[1 500 000, 2 000 000)` est laissée telle quelle.
- I-10 Idempotence : `normalize(normalize(x)) = normalize(x)`.
- I-11 `∀ x < 500 000 : normalize(x + 1 000 000) = x ∧ normalize(x + 500 000) = x`.
- I-12 `normalize(x) ≤ x`.

## F3. Résolution de l'état d'une pièce

L'instantané de possession `O` contient des ensembles d'identifiants
normalisés : `dresser`, `armoire`, `inventory`, `saddlebag` et `retainers`,
plus `dresserSets : ℕ ⇀ SlotMask`, qui donne les emplacements enregistrés
pour chaque ensemble présent dans la coiffeuse.

`state(s, p, O, C)` pour une pièce `p` d'un ensemble `s` vaut la **première**
valeur vraie dans cet ordre de priorité :

| Rang | État             | Condition                                                         |
|-----:|------------------|-------------------------------------------------------------------|
| 1    | `Registered`     | `p.slot ∈ O.dresserSets(s.setId)`                                 |
| 2    | `InArmoire`      | `p.itemId ∈ O.armoire`                                            |
| 3    | `InDresser`      | `p.itemId ∈ O.dresser`                                            |
| 4    | `InOtherSet`     | `∃ s' ∈ C, s' ≠ s, p' ∈ s'.pieces : p'.itemId = p.itemId ∧ p'.slot ∈ O.dresserSets(s'.setId)` |
| 5    | `InInventory`    | `p.itemId ∈ O.inventory`                                          |
| 6    | `InSaddlebag`    | `p.itemId ∈ O.saddlebag`                                          |
| 7    | `InRetainer`     | `p.itemId ∈ O.retainers`                                          |
| 8    | `Missing`        | sinon                                                             |

- R-20 La résolution suit strictement la priorité ci-dessus.
- R-21 Les identifiants bruts sont normalisés (F2) avant d'entrer dans `O`.
- I-20 `state` est total : il renvoie toujours exactement un état.
- I-21 Monotonie : ajouter un objet à une source de `O` ne fait jamais
  descendre une pièce dans l'ordre de priorité (son rang ne peut que diminuer).

## F4. Progression d'un ensemble

Pour un ensemble `s` et des options `Opt`, chaque pièce reçoit un statut de
comptage parmi `Counted`, `ExcludedArmoire` et `ExcludedGender` (voir F5 et F6).

```
counted   = { p | statut(p) = Counted }
total     = |counted|
acquired  = |{ p ∈ counted | state(p) ∈ {Registered, InDresser, InOtherSet} ∨ (state(p) = InArmoire ∧ Opt.armoire = CountAsAcquired) }|
owned     = |{ p ∈ counted | state(p) ≠ Missing }|
```
- R-35 Une pièce rangée individuellement dans la coiffeuse (`InDresser`) est
  acquise, comme une pièce enregistrée dans l'ensemble. Une pièce `InOtherSet`
  (déjà enregistrée dans un autre ensemble) l'est aussi (décision utilisateur
  du 2026-12-21, R-320 : deux ensembles qui ne diffèrent que d'une pièce sont
  tous deux complets si cette pièce est à la coiffeuse ou au bahut). Une pièce
  de l'inventaire, de la sacoche ou d'un servant ne l'est pas.
  Décision utilisateur du 2026-12-20 : beaucoup de pièces (ex. Tenue de
  Hraesvelgr) ne sont pas acceptées par le bahut et restent à l'unité dans
  la coiffeuse.
- R-36 Pièces à ranger : `toStore = |{ p ∈ counted | state(p) ∈ {InInventory,
  InSaddlebag, InRetainer} }|` (possédées mais pas encore à la coiffeuse ni au
  bahut). Vocabulaire de l'interface (décision utilisateur du 2026-12-20) : une
  pièce `acquired` est dite **obtenue**, une pièce de `toStore` **à ranger** ;
  le mot « possédée » n'est plus affiché. Une pièce `InOtherSet` est obtenue
  (R-35), donc pas à ranger.
- R-30 `Complete` si `total > 0 ∧ acquired = total`.
- R-31 `Complete` aussi si `total = 0` et qu'au moins une pièce est
  `ExcludedArmoire` (toutes les pièces restantes sont au bahut).
- R-32 `NotApplicable` si `total = 0` et qu'aucune pièce n'est
  `ExcludedArmoire` (toutes sont exclues par le sexe).
- R-33 `NotStarted` si `total > 0 ∧ owned = 0`.
- R-34 `InProgress` dans tous les autres cas.
- I-30 `0 ≤ acquired ≤ owned ≤ total ≤ |s.pieces|`.
- I-31 Chaque ensemble a exactement un état de complétion.

## F5. Politique du bahut

`Opt.armoire ∈ { CountAsAcquired (défaut), Exclude }`
- R-40 `CountAsAcquired` : une pièce `InArmoire` est `Counted` et compte comme acquise.
- R-41 `Exclude` : une pièce `InArmoire` est `ExcludedArmoire` et sort du total.
- I-40 La politique ne change pas `state(p)` ; elle ne change que le comptage.
- I-42 Complétude par la coiffeuse ou le bahut : si chaque pièce non exclue
  pour cause de sexe est `Registered`, `InDresser` ou `InArmoire`, et qu'il en existe au moins une,
  l'ensemble est `Complete`, quelle que soit la politique du bahut. Autrement
  dit, il suffit d'avoir chaque pièce soit dans l'ensemble, soit à l'unité
  dans la coiffeuse, soit au bahut. Cela vaut aussi quand l'objet est présent
  ailleurs (inventaire, autre ensemble…), car `InArmoire` a priorité sur ces
  états (F3).
- I-41 Changer de politique ne change jamais le fait qu'un ensemble soit
  `Complete` : seules les pièces au bahut changent de comptage, et elles
  comptent comme acquises dans les deux cas.

## F6. Sexe

`Opt.character : Gender?` (inconnu si le personnage n'est pas chargé) et
`Opt.oppositeGenderPieces ∈ { Include (défaut), Exclude }`.
- R-50 Une pièce est *réservée à l'autre sexe* si `character` est connu et
  que sa restriction est `MaleOnly` (personnage féminin) ou `FemaleOnly`
  (personnage masculin).
- R-51 Avec `Exclude`, une pièce réservée à l'autre sexe est `ExcludedGender`.
  Ce statut l'emporte sur `ExcludedArmoire`.
- R-52 Si `character` est inconnu, aucune pièce n'est exclue pour cause de sexe.
- R-53 Sexe d'un ensemble : `Unisex` si toutes ses pièces sont `Unisex` ;
  `Male` (resp. `Female`) si toutes les pièces non unisexes sont `MaleOnly`
  (resp. `FemaleOnly`) ; `Mixed` sinon.
- R-54 Filtre d'ensembles `GenderFilter ∈ { Any, Wearable, OppositeOnly }`.
  `Wearable` garde les sexes `Unisex`, `Mixed` et celui du personnage ;
  `OppositeOnly` ne garde que le sexe opposé. Si le personnage est inconnu,
  `Wearable` et `OppositeOnly` se comportent comme `Any`.

## F7. Métadonnées de sources

Fichier JSON embarqué :
`{ "version": 1, "sets": { "<setId>": [ { "category": "...", "label": "..." } ] } }`.
- R-60 L'analyse ne lève jamais d'exception sur une entrée invalide. Elle
  renvoie un résultat vide accompagné de diagnostics.
- R-61 Une clé non numérique, nulle ou hors de `ℕ⁺` est ignorée, avec un diagnostic.
- R-62 Une source sans `category` non vide est ignorée ; un `label` absent
  devient la chaîne vide.
- R-63 Les catégories sont comparées sans tenir compte de la casse ;
  `Premium` et `Event` sont reconnues comme drapeaux dédiés.
- R-64 Une version différente de 1 donne un résultat vide et un diagnostic.
- R-65 Construction (DataGen) : une source FFXIV Collect donne une source
  de même catégorie. Si une pièce de l'ensemble figure dans la liste de la
  boutique en ligne (LuminaSupplemental, `StoreItem`) et qu'aucune source `Premium` n'existe, on ajoute
  `Premium / "Mog Station"`.
- I-60 Aller-retour : `parse(serialize(m)) = m` pour toute métadonnée valide `m`.

## F8. Filtrage et recherche

`Query ::= ⟨text, states ⊆ CompletionState, gender: GenderFilter, include ⊆ Category, exclude ⊆ Category, sort⟩`
- R-70 La recherche textuelle ignore la casse et les diacritiques. Elle
  porte sur le nom de l'ensemble et sur ceux de ses pièces. Le texte est
  d'abord débarrassé de ses caractères de contrôle et de format (catégories
  Unicode Cc/Cf, que la comparaison ICU ignorerait), puis rogné ; un texte
  devenu vide ou blanc correspond à tout.
- R-71 Le texte est traité littéralement : aucune interprétation regex ou joker.
- R-72 `states` vide signifie « tous les états ».
- R-73 `include` non vide : un ensemble est gardé s'il a au moins une
  source dans `include`. Un ensemble sans métadonnées a la catégorie
  implicite `Unknown`.
- R-74 `exclude` : un ensemble est retiré si l'une de ses sources est dans
  `exclude`. `exclude` l'emporte sur `include`.
- R-75 Tri stable : par nom (culture-invariant, sans diacritiques), par
  `setId` ou par pourcentage `acquired/total`. Les égalités sont départagées
  par `setId`.
- I-70 Le filtre est une restriction : `filter(xs, q) ⊆ xs`, et l'ordre
  relatif est préservé avant le tri.
- I-71 Une requête neutre (texte vide, ensembles vides, `Any`) garde tout.
- I-72 Idempotence : `filter(filter(xs, q), q) = filter(xs, q)`.

## F9. Cache de possession par personnage

Les sources `dresser`, `armoire`, `saddlebag` et `retainer:<id>` ne sont
lisibles que lorsque le jeu les a chargées. `inventory` est toujours lisible.

```
SourceReading ::= Unavailable | Loaded(items: Set ℕ, setSlots?: ℕ ⇀ SlotMask)
Cache         ::= ⟨contentId: ℕ64, sources: Key ⇀ ⟨items, setSlots, capturedAt⟩⟩
```
- R-80 Fusion : pour chaque clé, une lecture `Loaded` remplace l'entrée du
  cache (`capturedAt := now`). Une lecture `Unavailable` conserve l'entrée
  existante.
- R-81 `Loaded(∅)` est une information : une source vide remplace un cache
  non vide. Elle ne vaut pas `Unavailable`.
- R-82 Un cache dont le `contentId` diffère du personnage courant est ignoré.
- R-83 Un cache illisible (JSON invalide, version inconnue) est traité comme
  absent, sans exception.
- R-84 Les servants sont indépendants : la lecture du servant A ne modifie
  pas l'entrée du servant B. `retainers` est l'union de tous les servants.
- R-85 Une source sans lecture ni cache est signalée comme inconnue dans
  l'instantané effectif, pour que l'interface puisse avertir l'utilisateur.
- I-80 Aller-retour de sérialisation : `deserialize(serialize(c)) = c`.
- I-81 `merge(merge(c, L), L)` et `merge(c, L)` ont les mêmes sources, aux
  horodatages près.

## F11. Vue d'ensemble

`view(C, O, Opt, M)` produit les entrées de l'interface, un résumé et la liste
des catégories disponibles.
- R-100 Une entrée par ensemble du catalogue, dans l'ordre du catalogue.
  Chaque entrée porte la progression (F4), le sexe de l'ensemble (R-53) et
  ses sources (`M`).
- R-101 Résumé : `sets` = nombre d'ensembles hors `NotApplicable` ;
  `complete` = nombre d'ensembles `Complete` ; `pieces = Σ total` ;
  `acquired = Σ acquired`.
- R-102 Catégories : union des catégories des sources des ensembles du
  catalogue, dédoublonnées sans tenir compte de la casse (la première
  graphie rencontrée est conservée) et triées. `Unknown` s'y ajoute si au
  moins un ensemble n'a pas de métadonnées.
- R-103 Les métadonnées d'un ensemble absent du catalogue sont ignorées.
- I-100 `complete ≤ sets ≤ |C|` et `acquired ≤ pieces`.

## F12. Catalogue des collectables (mascottes, montures, cartes)

```
Kind        ::= Minion | Mount | TripleTriadCard | Emote | Hairstyle | Orchestrion | PortraitFrame
              | FashionAccessory | Facewear | BlueMagic | Beast
RawRow      ::= ⟨id, name, icon, order, rarity, recipes⟩   (feuilles du jeu, voir F15)
Collectible ::= ⟨kind, id, name, icon, order, rarity, variants: Seq ℕ⁺, recipes: Seq (Seq ℕ⁺)⟩
variantOf   : ℕ ⇀ ℕ                                    (table de variantes revue, par type)
```
- R-110 Une ligne avec `id = 0` est ignorée.
- R-111 Une ligne au nom vide ou blanc est ignorée (ligne de remplissage).
- R-112 Une ligne avec `icon = 0` est ignorée (contenu jamais sorti, ex. 13
  montures du jeu).
- R-113 Si deux lignes ont le même `id`, seule la première est conservée.
- R-114 Une ligne `v` avec `variantOf(v) = t`, où `t` est une ligne
  conservée qui n'est pas elle-même une variante, est fusionnée dans `t` :
  elle n'est pas listée et `v ∈ t.variants`. Sinon (cible absente, cible
  elle-même variante, ou `t = v`), `v` est listée normalement.
- I-110 Le catalogue est trié par `id` croissant et les `id` sont uniques.
- I-111 `∀ c : c.id ∈ c.variants`, `c.id = min(c.variants)`, les variantes
  sont triées, et deux collectables n'ont aucune variante commune.
- I-112 La construction est déterministe.

Table de variantes (vérifiée sur les données du jeu et de FFXIV Collect) :
mascottes `68, 69, 70 → 67` (héros de la Lumière) et `72, 73, 74 → 71`
(dirigeant miniature, une apparence par Grande Compagnie).

## F13. Vue et filtres des collectables

`unlocked : (ℕ → Bool)?`, inconnu (`null`) si aucun personnage n'est chargé.
- R-120 Un collectable est possédé si et seulement si l'une de ses variantes
  est débloquée.
- R-121 Si `unlocked` est inconnu, la vue est marquée `Known = false` et
  aucun collectable n'est possédé.
- R-122 Sources : concaténation de `M(v)` pour `v ∈ variants`, dans l'ordre,
  sans doublon exact.
- R-123 Résumé : `owned` et `total` portent sur tout le catalogue, pas sur
  la liste filtrée.
- R-124 Catégories : même règle que R-102.
- R-125 La recherche textuelle porte sur le nom, avec les mêmes règles que
  R-70 et R-71.
- R-126 Filtre de possession `All | Owned | Missing`. Si la possession est
  inconnue, ce filtre est ignoré (il vaut `All`).
- R-127 Filtres de catégories : mêmes règles que R-73 et R-74.
- R-128 Tri par ordre du jeu (`order`, qui pour les cartes est leur numéro),
  par nom ou par `id`. Les égalités sont départagées par `id` croissant ;
  l'ordre décroissant n'inverse que le critère principal.
- I-120 Le filtre est une restriction, idempotente, et une requête neutre
  garde tout.

## F14. Sources des collectables (DataGen)

- R-130 L'identifiant d'un collectable FFXIV Collect est sa propriété `id`
  (identique à la ligne de la feuille du jeu), jamais `item_id`, qui est
  l'objet qui le débloque.
- R-131 Les règles de robustesse R-60 à R-62 s'appliquent.
- R-132 Un fichier par type (`minion-sources.json`, `mount-sources.json`,
  `card-sources.json`, `emote-sources.json`, `hairstyle-sources.json`,
  `orchestrion-sources.json`), au format de F7 (version 1). Pour les
  coiffures, l'`id` FFXIV Collect est l'`UnlockLink` (R-141). Les cadres de
  portrait n'ont pas de fichier : leurs sources viennent du jeu (R-144).
- R-133 Le module F10 (P-0) reste inchangé : la possession est lue par le
  service Dalamud en lecture seule `IUnlockState`, sans accès à
  FFXIVClientStructs.

## F15. Emotes, coiffures, orchestrion, cadres de portrait

Correspondance avec les feuilles du jeu (vérifiée contre FFXIV Collect :
201 emotes, 54 coiffures, 886 rouleaux) :
- R-140 Emote : ligne `Emote`. Seules les emotes avec un déblocage
  (`UnlockLink ≠ 0`) et une commande texte (`TextCommand ≠ 0`) sont des
  collectables ; les autres (emotes de base, ou temporaires d'événement
  comme « Boule de neige ») ont un nom vide pour F12 (R-111).
- R-141 Coiffure : groupe des lignes `CharaMakeCustomize` de même
  `UnlockLink ≠ 0` (une ligne par race et sexe). `id = UnlockLink`,
  icône de la première ligne, `order = id`. Nom : titre de l'objet qui la
  débloque (R-142), ou à défaut le texte d'aide du jeu.
- R-142 Titre d'un objet, dans toutes les langues du client :
  1. le texte entre le premier guillemet ouvrant (`“`, `„`, `«`, `"`,
     `「`, `『`) et le dernier guillemet fermant correspondant (`”`, `“`,
     `»`, `"`, `」`, `』`) qui le suit ; sinon le texte après le premier
     deux-points (`:` ou `：`) ; sinon le nom entier ;
  2. puis, si ce texte contient ` - `, la partie après le premier ` - `
     (« Modern Aesthetics - Curls » → « Curls », « Magazin „Moderne
     Ästhetik - Locken“ » → « Locken », « ヘアカタログ:カーリー » →
     « カーリー »).
  Chaque étape est sans espaces aux bords ; si une étape donne un texte
  vide, on garde le texte de l'étape précédente. Ne lève jamais d'exception.
- R-143 Orchestrion : ligne `Orchestrion` ; `order` = `OrchestrionUiparam.Order`.
- R-144 Cadre de portrait : ligne `BannerFrame`, `order = SortKey`, icône =
  image du cadre (`Image`, ou `Icon` si absente). Ses sources viennent du
  jeu : catégorie = catégorie du cadre (`CharaCardDesignCategory`),
  libellé = indice d'obtention sans le préfixe « Obtention : ».
- R-145 La possession est lue par `IUnlockState` (R-133) : emotes,
  orchestrion et cadres par leur ligne ; coiffures par une ligne
  représentative du groupe.

## F16. Partitions abîmées (orchestrion)

Une partition abîmée (« Rouleau abîmé “…” », *Faded Copy*) est un objet
qu'une recette d'artisanat transforme en rouleau d'orchestrion ; une recette
peut en demander plusieurs différentes (ex. « Eternal Wind » en demande 3).
```
Recipe   ::= ⟨result: item, ingredients: Seq item⟩
roll     : item ⇀ orchestrion                (objets « rouleau »)
faded    : Set item                          (partitions abîmées)
recipes(o) = { ingredients(r) ∩ faded | r, roll(result(r)) = o } \ {∅}
held       = inventaire ∪ sacoche ∪ servants   (instantané F9, items normalisés)
```
- R-150 Les recettes d'un rouleau sont `recipes(o)`, chaque recette réduite
  à ses partitions abîmées (ensemble trié, sans doublon) ; les recettes sans
  partition ou dont le résultat n'est pas un rouleau sont ignorées ; les
  recettes identiques sont fusionnées.
- R-151 Dans le catalogue (F12), les recettes d'un collectable sont l'union
  de celles de ses variantes, triées (ordre lexicographique), sans doublon,
  sans identifiant 0.
- R-152 État de partition d'une entrée : `None` si le rouleau est possédé
  (une partition ne sert alors à rien) ; sinon `Complete` si une recette est
  entièrement détenue (`⊆ held`), sinon `Partial` si une partition d'une
  recette est détenue, sinon `None`. Les partitions détenues sont listées avec leur
  emplacement (inventaire, sacoche, servants), dans l'ordre des recettes.
- R-153 Si l'instantané des objets est inconnu, l'état est `None` et la vue
  le signale (`HoldingsKnown = false`).
- R-154 Filtre `Restorable` : entrées non possédées dont l'état n'est pas
  `None` ; si la possession est inconnue (R-121), entrées dont l'état n'est
  pas `None`.
- R-155 Identification des partitions abîmées : ingrédient d'une recette
  dont le résultat est un rouleau, de la même catégorie d'objet que les
  rouleaux, qui n'est pas lui-même un rouleau et n'est le résultat d'aucune
  recette. (Les rouleaux vierges, de même catégorie, sont fabricables et
  donc exclus ; sur les données réelles : exactement 75 partitions.)
- I-150 `Complete ⇒` toutes les partitions d'au moins une recette figurent
  dans la liste des partitions détenues ; `None ⇔` la liste est vide.

## F17. Mémoire des déblocages

Certains états de déblocage ne sont lus par le jeu que dans une interface
précise (ex. cadres de portrait : uniquement quand l'éditeur de portrait est
ouvert) ; le reste du temps, `IUnlockState` répond « non débloqué ». Or un
déblocage est définitif.
```
UnlockCache ::= Kind ⇀ Set ℕ⁺          (un fichier par personnage)
```
- R-160 Le cache d'un personnage est l'union, par type, de tous les
  déblocages déjà lus pour lui : `merge(c, live)(k) = c(k) ∪ live(k)`.
- R-161 Un collectable est possédé s'il est débloqué dans la lecture en
  cours ou dans le cache (R-120 s'applique à cette union).
- R-162 Format JSON `{"version": 1, "unlocked": {"<Kind>": [ids…]}}`. La
  lecture ne lève jamais d'exception : document invalide ou version
  inconnue ⇒ pas de cache ; type inconnu, identifiant non entier, nul,
  négatif ou hors `uint` ⇒ ignoré.
- R-163 Le cache n'est réécrit que si son contenu change, par écriture
  atomique (fichier temporaire puis remplacement).
- I-160 `merge` est croissant (`c ⊆ merge(c, l)`, `l ⊆ merge(c, l)`),
  idempotent et commutatif, sauf pour les onglets à rangs (R-1542) ; `parse(serialize(c)) = c`.

## F18. Accessoires, lunettes, magies bleues, bêtes

Correspondance avec les feuilles du jeu (vérifiée contre FFXIV Collect :
52 accessoires, 61 lunettes, 124 magies bleues, 50 bêtes) :
- R-170 Accessoire de mode : ligne `Ornament`, nom `Singular`, ordre
  `Order`. Les lignes dont l'icône est partagée avec une autre ligne
  (icône générique) sont ignorées : ce sont 4 anciennes lunettes devenues
  des accessoires de visage.
- R-171 Lunettes : ligne `GlassesStyle` (un modèle, décliné en couleurs)
  débloquée par au moins un objet (R-174) ; les autres sont des lignes de
  développement (nom provisoire « ●… »). Nom `Name`, ordre `Order`.
- R-172 Magie bleue : ligne `AozAction` ; nom de l'action liée, icône et
  numéro (`order`, affiché comme celui des cartes) de `AozActionTransient`.
- R-173 Bête (dresseur) : ligne `XBMPet`, lue en brut car la définition de
  la feuille fournie par Dalamud ne correspond plus aux données du jeu ;
  colonne 0 = ligne `Pet` portant le nom, colonne 4 = icône. Une bête sans
  icône est ignorée (R-112). La possession est lue par
  `IsXBMPetUnlocked`, qui n'utilise que l'identifiant de la ligne.
- R-174 Sources des lunettes : FFXIV Collect n'utilise pas les lignes du
  jeu ; ses entrées sont indexées par l'objet qui les débloque
  (`item_id`), puis rapportées au modèle via `Item.AdditionalData`
  (ligne `Glasses`) et `Glasses.Style`.
- R-175 `remap(M, f)` : la source de la clé `k` va à `f(k)` ; les clés sans
  image sont abandonnées ; plusieurs clés de même image concatènent leurs
  sources dans l'ordre croissant des clés, sans doublon exact. Clé ou image
  nulle : abandonnée.

## F19. Traduction

- R-180 L'interface suit la langue du client du jeu : japonais, anglais,
  allemand ou français. Une langue inconnue retombe sur l'anglais.
- R-181 Chaque texte de l'interface existe dans les quatre langues, non
  vide, et utilise les mêmes paramètres (`{0}`, `{1}`…) dans chaque
  langue. Aucun texte ne contient `#` (réservé aux identifiants ImGui).
  Les termes du jeu (Coiffeuse mirage, Bahut personnel, Sacoche chocobo…)
  reprennent ceux du client.
- R-182 Les données du jeu (noms, catégories de cadres) sont lues dans la
  langue du client. Les sources FFXIV Collect sont générées dans chaque
  langue : la catégorie reste la clé anglaise (filtres stables, R-73), le
  libellé est celui de la langue s'il existe une entrée de même `id`
  avec le même nombre de sources, sinon le libellé anglais.
- R-183 Nom affiché d'une catégorie, par ordre de priorité : la table
  revue du plugin (traductions propres, dont tout le japonais, que FFXIV
  Collect ne traduit presque pas) ; sinon la table générée depuis FFXIV
  Collect (catégorie anglaise → nom localisé) si le nom diffère de la clé ;
  sinon la clé. Recherche insensible à la casse. `Unknown` et le libellé
  « Mog Station » ont une traduction propre. En anglais, la clé est
  affichée telle quelle, sauf `Unknown`.
- R-184 Le format d'un nombre ou d'un texte formaté ne dépend jamais de la
  culture de la machine.

## F20. Récapitulatif

```
ProgressItem ::= ⟨section, id, owned: Bool, expansion: ℕ?⟩
section      ::= Outfit | <Kind>
```
- R-190 Un ensemble de tenues compte comme un objet, possédé s'il est
  `Complete` ; les ensembles `NotApplicable` ne comptent pas (comme R-100).
  Un collectable compte comme un objet, possédé selon F13/F17.
- R-191 Par section : `owned` et `total` sur toute la section (pas la liste
  filtrée) ; `known` vaut faux si la possession de la section est inconnue
  (aucun personnage), ses objets comptant alors comme non possédés.
- R-192 Global : somme de toutes les sections ; par extension : somme sur
  toutes les sections des objets de cette extension, extension inconnue en
  dernier.
- I-190 `Σ sections = global = Σ extensions` (pour `owned` et `total`) et
  `0 ≤ owned ≤ total` partout.

## F21. Extensions

- R-200 L'extension d'un objet se déduit du patch d'origine donné par
  FFXIV Collect (`"patch": "7.57"`) : version majeure `m` ⇒ extension
  `m − 2` (2.x A Realm Reborn = 0, 3.x Heavensward = 1, … 7.x Dawntrail = 5).
  Seule la version majeure (chiffres ASCII avant le premier point) compte :
  « 3.55a » ⇒ Heavensward. Patch absent, sans version majeure lisible, ou de
  version majeure < 2 ⇒ extension inconnue.
  Le nom d'une extension est celui de la feuille `ExVersion` du jeu, dans
  la langue du client.
- R-201 Fichier `patches.json` (`{"version": 1, "kinds": {"<fichier>":
  {"<id>": "<patch>"}}}`), indexé comme les fichiers de sources (les
  lunettes par objet, ramenées au modèle par R-175 : premier patch par clé
  croissante). Lecture sans exception ; entrée invalide ignorée.
- R-201a Tenues : le patch FFXIV Collect d'un ensemble est celui de son ajout
  à la coiffeuse mirage (7.x pour tous). On retient donc le patch de la pièce
  la plus récente de l'ensemble, d'après la table objet → patch de
  LuminaSupplemental (`ItemPatch`) ; si une pièce y est inconnue, le patch
  FFXIV Collect.
- R-202 Patch d'un collectable : celui de son `id`, sinon celui de la
  première variante qui en a un. Patch d'un ensemble : celui de son `id`.
- R-203 Regroupement : groupes triés par extension croissante, extension
  inconnue en dernier, ordre relatif conservé dans chaque groupe ; aucun
  groupe vide.
- I-200 Le regroupement est une partition de la liste (aucun objet perdu ni
  dupliqué).

## F22. Liste de souhaits

- R-210 Une entrée de la liste est `⟨section, id⟩`, stockée comme texte
  `"<section>:<id>"` (ex. `Minion:12`, `Outfit:45405`). Lecture : section
  connue (casse exacte), `id` entier décimal `> 0` tenant sur 32 bits, sans
  espace, signe ni zéro initial (forme canonique) ; sinon l'entrée est ignorée.
- R-211 Basculer une entrée l'ajoute si absente, la retire sinon. La liste
  est un ensemble (pas de doublon).
- R-212 La vue « Liste de souhaits » montre, par section, les objets de la
  liste qui existent dans le catalogue, avec leur état et leurs sources ;
  les entrées inconnues du catalogue sont ignorées à l'affichage, pas
  supprimées. Option : masquer les objets obtenus.

## F23. Filtre de sources explicite

- R-220 Pour chaque catégorie, deux choix indépendants dans l'interface :
  « Inclure » et « Exclure ». Cocher l'un décoche l'autre : une catégorie
  n'est jamais à la fois incluse et exclue (I-220). Les règles R-73/R-74
  sont inchangées.

## F24. Paramètres généraux

```
ContentExclusion ::= ⟨premium: Bool, events: Bool⟩
excluded(c)      ::= {Premium | c.premium} ∪ {Event | c.events}
```
- R-230 Paramètres valables pour toutes les sections : exclure le contenu de
  la boutique (catégorie `Premium`), exclure le contenu des événements
  saisonniers (catégorie `Event` : FFXIV Collect ne distingue pas un
  événement passé d'un événement en cours), exclure le sexe opposé
  (`OppositeGenderPolicy.Exclude`, F5 ; seules les tenues sont sexuées),
  grouper par extension. Depuis R-314, les exclusions « boutique » et
  « événements » ne sont plus proposées et sont ignorées.
- R-231 Un objet (ensemble ou collectable) est exclu ssi il a au moins une
  source et que la catégorie de chacune de ses sources est exclue
  (comparaison insensible à la casse). Un objet qui s'obtient aussi
  autrement reste compté ; un objet sans source connue n'est jamais exclu.
  Un ensemble réservé au genre opposé est exclu par son propre filtre (R-1111).
- R-232 Un objet exclu, possédé ou non, ne compte dans aucun total (section,
  récapitulatif, extension), n'apparaît pas dans la liste de sa section, et
  ses catégories ne sont proposées dans le filtre de sources que si un objet
  non exclu les porte. Il reste affiché dans la liste de souhaits s'il y a
  été ajouté (marqué exclu).
- R-233 Une vue indique le nombre d'objets exclus.
- R-234 Regroupement effectif d'une section = réglage global ∨ réglage de la
  section.
- I-230 `total(c) = total(aucune exclusion) − exclus(c)`, `possédés ≤ total`,
  et sans exclusion la vue est identique à celle de F11/F13.

## F25. Liste de souhaits : objets obtenus

- R-240 Une liste par personnage (clé : identifiant du personnage en
  hexadécimal sur 16 chiffres), car « obtenu » dépend du personnage.
  L'ancienne liste commune est transférée au premier personnage qui accède à
  sa liste, puis vidée. Identifiant 0 (aucun personnage) : pas de liste.
- R-241 Un objet obtenu ne peut pas être ajouté (la liste est inchangée) ;
  il peut être retiré. « Obtenu » : collectable possédé, ensemble `Complete`,
  possession connue.
- R-242 Nettoyage : toute entrée valide dont l'objet est obtenu est retirée,
  dès que la possession est connue. Les entrées malformées, d'objets
  inconnus ou non obtenus sont conservées.
- R-243 L'étoile n'est pas proposée pour un objet obtenu.
- I-240 Après nettoyage, aucune entrée n'est obtenue ; le nettoyage est
  idempotent.

## F26. Hauts faits

- R-250 Catalogue : lignes `Achievement` de nom, catégorie et icône non
  vides (R-110 à R-113). `Order = ordre du type · 10⁷ + ordre de la
  catégorie · 10⁴ + ordre` (type ≤ 213, catégorie ≤ 999, ordre ≤ 9999), `Rarity` = points, description conservée.
- R-251 Une source par haut fait, de libellé le nom (langue du client) de sa
  catégorie. Catégorie de filtre, d'après les noms anglais : type `Legacy`
  ⇒ `Legacy` ; sinon catégorie `Seasonal Events` ⇒ `Event` (F24) ; sinon le
  nom anglais du type. Le nom affiché d'une catégorie est celui du jeu.
- R-252 Obtenu : `IUnlockState.IsAchievementComplete`, qui ne lit que l'état
  chargé par le jeu ; la liste n'est chargée qu'après ouverture de la fenêtre
  des hauts faits du jeu. Les hauts faits lus sont conservés dans le cache
  (F17). Tant que la liste n'a pas été chargée pendant la session, un message
  le signale.
- R-253 Paramètre général : exclure le contenu hérité (catégorie `Legacy`,
  F24).
- R-254 Patch : celui de FFXIV Collect (`achievements`), extension par R-200.

## F29. Titres

```
TitleRow    ::= ⟨id, masculin, féminin, préfixe: Bool, order⟩
TitleReward ::= ⟨titre, haut fait, nom du haut fait, icône, source du haut fait (R-251)⟩
```
- R-290 Catalogue : une ligne `Title` est un collectable si son nom n'est pas
  vide. Nom : formes masculine et féminine sans espaces aux bords ; si elles
  sont égales ou si l'une est vide, une seule ; sinon `masculin / féminin` ;
  toutes deux vides : pas un collectable (R-111). `order = Title.Order`.
  Pas de description (R-322).
- R-291 Sources : une par haut fait qui décerne le titre (colonne `Title` de
  `Achievement`), dans l'ordre croissant des hauts faits, sans doublon :
  catégorie = celle du haut fait (R-251, donc `Legacy` et `Event` comptent
  pour F24), libellé = nom du haut fait. Sans haut fait : aucune source
  (source inconnue). Icône : celle du premier de ces hauts faits, 0 sinon. Une
  récompense vers un titre absent du catalogue est ignorée.
- R-292 Patch : celui du premier de ces hauts faits qui a un patch (R-254) ;
  sinon inconnu.
- R-293 Possession : `IUnlockState.IsTitleUnlocked`, lue seulement quand le jeu
  a chargé la liste des titres (`IsTitleListLoaded`) ; sinon rien n'est lu, et
  le cache F17 garde les titres déjà vus. Avertissement comme R-252, avec
  `Text.TitlesNotLoaded`, dans les deux fenêtres (R-281). La section vient
  après les hauts faits.
- R-294 Un titre sans haut fait n'a pas d'icône : par exception à R-112, un
  titre d'icône 0 reste un collectable (affiché sans icône).

## F30. Finitions de l'interface native

L'interface native est l'interface principale ; ImGui ne reçoit que ce qu'il
faut pour rester cohérente (souhaits de pièces, majuscules).

- R-300 Majuscule : `Names.Capitalize` met en majuscule (invariante) le premier
  caractère (point de code) s'il est une lettre minuscule ; le reste est
  inchangé ; `null` reste `null`. Appliquée aux noms de contenu tirés du jeu,
  dans les deux fenêtres : collectables (F12), chaque forme d'un titre (R-290),
  ensembles et pièces (F1). Pas aux libellés d'interface, sources ni catégories.
- R-301 Cadres de portrait : dans la fenêtre native, leurs lignes n'ont pas de
  colonne d'icône (`DisplayRows.ShowsIcon`).
- R-302 Infobulle d'objet : dans la fenêtre native, l'icône d'une ligne montre
  l'infobulle du jeu de l'objet associé, s'il y en a un : la pièce elle-même,
  l'objet d'ensemble, ou pour un collectable l'objet qui le débloque.
  `ItemUnlocks.Build` associe à `(type, id)` le plus petit identifiant d'objet
  dont l'action (`ItemAction.Action`) débloque ce collectable : 853 mascotte
  (`Data[0]`), 1322 monture (`Data[0]`), 3357 carte (`AdditionalData`), 25183
  orchestrion (`AdditionalData`), 20086 accessoire de mode (`Data[0]`), 2633
  lien de déblocage (`Data[0]`) : la coiffure de même identifiant et les emotes
  de ce `UnlockLink` ; accessoires de visage : R-174. Identifiants nuls ignorés.
  Le reste de la ligne garde son infobulle de texte.

```
OutfitPiece ::= section de la liste de souhaits, identifiant = objet de la pièce
manquante(p) ⇔ p.Counting = Counted ∧ p.State = Missing
```
- R-303 Souhaits de pièces : on souhaite des pièces, plus des ensembles. Clé
  `OutfitPiece:<objet>`. La case d'un ensemble est cochée si l'ensemble a au
  moins une pièce manquante et qu'elles sont toutes souhaitées ; sans pièce
  manquante, pas de case. La cocher souhaite toutes ses pièces manquantes ; la
  décocher retire toutes ses pièces de la liste. Chaque pièce de l'ensemble
  sélectionné a sa propre case (comme R-241 : une pièce non manquante ne
  s'ajoute pas). Une pièce est obtenue (R-242) dès qu'elle n'est plus `Missing`
  dans le premier ensemble (ordre du catalogue) qui la contient ; une pièce
  d'aucun ensemble n'est jamais obtenue.
- R-304 Conversion : quand la possession des tenues est connue, chaque clé
  `Outfit:<ensemble>` est remplacée par les clés de ses pièces manquantes ; un
  ensemble absent du catalogue est retiré. Tant que la possession est inconnue,
  rien ne change. La conversion est idempotente.
- R-305 Lignes de pièces souhaitées : dans l'ordre du catalogue (premier
  ensemble qui contient la pièce), une ligne par pièce : icône et nom de la
  pièce, état (`Missing` → manquante, sinon obtenue ; inconnu sans possession),
  sources de l'ensemble, section = nom de l'ensemble, infobulle d'objet R-302.
  Elles remplacent les lignes d'ensembles de R-282, dans les deux fenêtres.
- R-306 (revue le 2026-12-23) Regroupement de la liste de souhaits native (choix non
  sauvegardé) : aucun par défaut, une seule liste dont une colonne dit l'onglet ; « par section » garde R-282 ; « par source » montre un en-tête
  par source distincte (`Catégorie — Libellé`, R-262) suivi du nombre d'objets,
  puis ses objets dans l'ordre de R-282. Un objet à plusieurs sources apparaît
  sous chacune, une fois par source distincte. Groupes triés par libellé
  (culture d'affichage, sans casse), « Source inconnue » en dernier.
- R-307 Ouvrir dans son onglet : chaque ligne de la liste de souhaits native a
  un bouton qui ouvre l'élément là où il se trouve : une pièce ouvre la page
  des tenues avec son ensemble sélectionné ; un collectable ouvre la page de sa
  section, la recherche réglée sur son nom exact et sur lui seul (R-1040), filtres d'état et
  d'extension remis à « tous » (R-277). Le menu contextuel natif n'est pas
  utilisé : il exige de lire les données d'événement du jeu (R-97).

## F31. Finitions de l'interface native (2)

- R-310 Barre d'outils d'une section (collectables et tenues) : recherche,
  bouton de filtres, bouton de réinitialisation, rien d'autre. Placeholder de
  la recherche : `Text.Search`. Le bouton de filtres a l'icône « filtre actif »
  dès qu'un filtre diffère de son défaut (état ou statut ≠ tous, extension ≠
  toutes, une source incluse ou exclue). Le décompte (R-276, R-283) ouvre le
  bandeau, devant les autres informations.
- R-311 Fenêtre de filtres : seulement ce qui concerne la section, dans cet
  ordre : filtres (état ou, pour les tenues, statut ; extension), tri et sens,
  réglages des tenues (tenues seulement), paramètres généraux, sources. Le
  filtre par sexe des tenues n'est plus proposé dans la fenêtre native (la
  réinitialisation le remet à « tous »).
- R-312 Statut des tenues : liste « Tous », puis chaque état de complétion ;
  choisir un état n'affiche que lui, « Tous » les affiche tous. Si les états
  affichés (réglés ailleurs) ne sont ni tous ni un seul, la liste montre
  « Personnalisé », qui ne change rien si on le choisit.
- R-313 Sources et paramètres généraux : une liste par ligne. Source :
  « Indifférent », « Inclure », « Exclure » (F23). Paramètres généraux :
  « Inclure », « Exclure » ; contenu hérité dans toutes les sections, contenu
  réservé au sexe opposé dans les tenues seulement. Libellés sans parenthèses.
- R-314 Les exclusions générales « boutique » et « événements » sont
  supprimées des deux fenêtres (redondantes avec F23) ; une valeur sauvegardée
  est ignorée. Remplacée par R-1110 : les deux filtres sont de retour, dans les paramètres.
- R-315 La case de souhait devient une étoile cliquable (`★`) : jaune si
  souhaité, grise sinon.
- R-469 Au survol de l'étoile (R-315), le curseur du jeu devient le doigt des
  éléments cliquables (drapeau `DrawFlags.ClickableCursor` de KTK).
- R-316 Défilement : quand les filtres changent, la liste revient en haut ;
  si la liste a des lignes mais qu'aucune n'est visible (position au-delà de
  la fin), elle revient en haut. Cocher un souhait ne fait pas défiler.
- R-295 Titres : le nom affiché est la forme du sexe du personnage (l'autre
  forme si celle-ci est vide) ; sans personnage, R-290. La recherche porte
  sur les deux formes. Les titres n'ont pas d'icône (R-291 et R-294 : icône 0,
  pas de colonne d'icône, R-301).

## F32. Finitions de l'interface native (3)

- R-320 Voir R-35 : une pièce `InOtherSet` est obtenue.
- R-321 Infobulle d'objet (R-302) au survol de l'icône **et du nom** d'une
  ligne : collectables, ensembles, pièces.
- R-322 Les titres n'ont pas de description (pas d'infobulle de texte) :
  R-290 ne produit plus « avant / après le nom ».
- R-323 Liste de souhaits « par section » : un en-tête par section (titre de
  la section, nombre de lignes), dans l'ordre de R-282 ; la colonne de section
  ne montre plus que l'ensemble d'une pièce. « Par source » : R-306.
- R-324 Page « Paramètres » de la fenêtre native (dernière entrée de la barre
  latérale), pour les réglages qui ne sont pas des filtres : notifications
  (message de fin d'ensemble, F27) et décompte des tenues (bahut, R-35). Ils
  quittent la fenêtre de filtres des tenues. Partagés avec ImGui.
- R-325 Colonne de numéro des cartes assez large pour « numéro ★★★★★ ».
- R-326 Menu d'objet : un clic droit sur l'icône ou le nom d'une ligne qui a
  un objet (R-302) ouvre un menu du jeu : « Essayer » si l'objet s'équipe,
  « Chercher la recette » si une recette le fabrique, « Copier le nom » ;
  dans la liste de souhaits, « Ouvrir dans son onglet » (R-307). Exception
  R-98.

## F33. Finitions de l'interface native (4)

- R-330 Zone d'objet : sur chaque ligne native qui montre un objet
  (collectables, liste de souhaits, ensembles, pièces, en-tête de l'ensemble
  sélectionné), une zone couvre l'icône et le nom. Au survol : infobulle
  d'objet du jeu s'il y a un objet (R-302), sinon l'infobulle de texte de la
  ligne. Clic droit : menu d'objet (R-326). Clic gauche sur la zone d'un
  ensemble : le sélectionne (R-286), la ligne sélectionnée reste en
  surbrillance (`SetRow.Selected`).
- R-331 Liste de souhaits : colonnes case, icône, nom, section, état,
  sources ; une ligne sans icône (titres, cadres) garde la place vide.
- R-332 Cadres de portrait : au survol de la zone d'un cadre, son image
  s'affiche en grand à droite de la liste, et disparaît à la sortie.
- R-333 Colonne de numéro : largeur selon la section (cartes : numéro et
  cinq étoiles ; magies bleues : numéro seul).
- R-334 Barre de titre de la fenêtre native : un bouton engrenage ouvre la
  page « Paramètres » (R-324).
- R-335 Fenêtre de filtres : fermée quand on change de page ; à chaque
  ouverture, accolée à la fenêtre principale (`WindowDock.Place`) : à droite
  s'il y a la place sur l'écran, sinon à gauche, sinon contre le bord droit ;
  même hauteur que le haut de la fenêtre principale, dans l'écran. Elle reste
  déplaçable.
- R-336 « Contenu 1.0 » (libellé : « Exclure le contenu de la 1.0 », R-445) (anciennement « contenu hérité ») : réglage de la
  page « Paramètres » (Inclure / Exclure), plus de la fenêtre de filtres. Le
  contenu réservé au sexe opposé reste un filtre des tenues. Remplacée par R-1110.
- R-337 Menu d'objet : « Essayer » aussi pour un objet qui débloque un
  accessoire de visage ; « Équiper » pour un accessoire de mode possédé, en
  premier.

## F34. Finitions de l'interface native (5)

- R-340 Cartes : la colonne de numéro ne montre que le numéro ; les étoiles
  (`ItemRow.Stars`, une par niveau) ont leur colonne, après le nom. Numéros
  étroits (magies bleues, cartes) : la colonne s'ajuste à trois chiffres.
- R-341 Regroupement par extension (`DisplayRows.GroupByExpansion`) : un
  en-tête « extension (n) » par extension, dans l'ordre F21 (inconnue en
  dernier), puis ses lignes dans l'ordre reçu. Choix « Regroupement » de la
  fenêtre de filtres de chaque onglet de collectables, non enregistré.
- R-342 Niveaux de cartes (`ItemRowOptions.Levels`) : seuls les niveaux
  choisis sont listés ; un ensemble vide ou nul les montre tous.
  `LevelChoices.Toggle` : cocher ou décocher un niveau ; tout coché ou rien
  coché revient à « tous » (ensemble vide). Une case par niveau dans la
  fenêtre de filtres de l'onglet des cartes.
- R-343 « Équiper » (R-337) : seulement si le jeu dit l'accessoire possédé au
  moment du clic droit.
- R-344 Ordre du tri : liste déroulante « Croissant / Décroissant » au lieu
  d'une case.
- R-345 Toute la ligne d'une liste native est surlignée au survol et porte
  l'infobulle (objet s'il y en a un, sinon le texte de la ligne) et le menu
  d'objet ; plus de zone « icône + nom » dans les listes (R-330 ne vaut plus
  que pour l'en-tête de l'ensemble choisi).
- R-346 Aperçu des cadres (R-332) : dans un panneau avec fond et bordure, à
  côté du nom de la ligne survolée, à sa hauteur, sans sortir de la liste.
  Remplacé par R-356.

## F35. Finitions de l'interface native (6)

- R-350 Numéros (remplace la colonne d'étoiles de R-340) : une seule colonne,
  texte `DisplayRows.NumberText` (« numéro », suivi pour les cartes d'une
  espace et des étoiles). Largeur : celle du plus large des gabarits
  `DisplayRows.NumberShapes` des lignes affichées (chiffres remplacés par
  « 0 », sans doublon), mesurée par le jeu, recalculée quand les lignes
  changent. Texte aligné à droite : les étoiles touchent le nom.
- R-351 L'onglet des cartes s'appelle « Triple Triad » dans toutes les
  langues.
- R-352 Texte d'attente de la recherche sans points de suspension.
- R-353 « Équiper » (R-337, R-343) : seulement si la ligne est obtenue et que
  le jeu dit l'accessoire possédé (`ItemMenus.CanEquip`).
- R-354 Paramètres : plus d'entrée dans la barre latérale ; un bouton rond
  (roue crantée, taille des boutons de la barre d'outils) dans la barre de
  titre, à gauche du bouton de fermeture, ouvre la page.
- R-355 Magies bleues : l'infobulle de la ligne est celle de l'action du sort
  (AozAction → Action) ; sans action, le texte de la ligne.
- R-356 Aperçu des cadres (remplace R-346) : une fenêtre à part, « Aperçu »,
  ouverte par un clic gauche sur la ligne ou l'entrée « Aperçu » du menu
  d'objet (`ItemAction.Preview`, en premier). Un autre cadre remplace
  l'image ; la fenêtre se ferme quand la page change. Plus d'aperçu au
  survol.
- R-357 Ensembles : le bandeau ne répète plus « Obtenus : x / y » quand le
  personnage est connu (`OutfitRows.Summary` vaut null) ; l'avis « Ensembles
  terminés… » le dit déjà.
- R-358 Une ligne verticale sépare la barre latérale de la page.
- R-359 Ensembles et pièces sur deux lignes (hauteur 40) : le nom sur toute la
  largeur en haut ; en dessous, en plus petit, les pièces et l'état
  (ensemble) ou l'emplacement et l'état avec sa raison (pièce).

## F36. Actions par type et bandeau de progression

- R-360 Menu d'objet (`ItemMenus.KindActions`), après « Aperçu » et
  « Équiper » : mascotte obtenue → « Appeler » ; monture obtenue →
  « Appeler / Renvoyer » ; titre → « Accéder aux hauts faits ». Rien pour une
  ligne non obtenue (sauf le titre).
- R-361 « Appeler » : `ActionManager.UseAction(Companion, id)` ; « Appeler /
  Renvoyer » : `UseAction(Mount, id)` (le jeu renvoie ce qui est déjà
  appelé). « Accéder aux hauts faits » : ouvre la fenêtre des hauts faits du
  jeu (`AgentAchievement.Show`), sans aller au haut fait (aucune fonction ne
  le permet). Exceptions de R-98, confinées à `ItemMenu`.
- R-362 Non faits, faute de fonction du jeu (il faudrait envoyer des paquets
  ou piloter les fenêtres du jeu) : favoris des mascottes, montures et
  émotes, « Utiliser ce titre », cornes d'appel et personnalisation des
  bêtes, « Exécuter » une émote.
- R-363 Aperçu (R-356) : la fenêtre ouverte montre la ligne à aperçu
  survolée ; elle reste collée à la fenêtre principale quand celle-ci bouge
  (replacée par `WindowDock` à chaque déplacement).
- R-364 Cartes Triple Triad : aperçu de l'image de la carte (icône
  87000 + numéro de ligne).
- R-365 Bandeau des onglets : une barre de progression et « x / y » à droite
  (`DisplayRows.Progress`) au lieu du texte « Obtenus : x / y » ; personnage
  inconnu : barre vide et « ? / y ». Ensembles : ensembles terminés, les
  pièces dans l'infobulle de la barre ; l'avis « Ensembles terminés… »
  disparaît. Les autres avis restent en texte, à droite. (Disposition
  remplacée par R-372.)

## F37. Finitions de l'interface native (7)

- R-370 Séparateurs verticaux visibles (rectangle de couleur, 2 px) : entre la
  barre latérale et la page, entre la liste des ensembles et le détail.
- R-371 Colonne des numéros (remplace la mesure de R-350) : largeur fixe par
  onglet, celle du gabarit le plus large possible
  (`DisplayRows.WidestNumber` : cartes « 0000 ★★★★★ », autres « 0000 »),
  le plus grand de sa mesure par le jeu et de l'estimation
  `DisplayRows.EstimateWidth` (chiffre 8, espace 4, étoile 14, autre 9,
  plus 6).
- R-372 Bandeau sur deux lignes : la barre occupe toute la largeur moins le
  compte « x / y », aligné à droite ; dessous, les avis, avertissements
  d'abord (`DisplayRows.BannerNotices`, ordre stable), en jaune s'il y a un
  avertissement.
- R-373 La fenêtre d'aperçu s'ouvre en arrivant sur un onglet qui l'utilise
  (cadres, cartes), sur la première ligne affichée.
- R-374 Cadres de portrait : tant qu'aucun cadre n'a été lu (cache vide),
  avertissement « ouvrez une fois l'éditeur de portrait ».
- R-375 Paramètres, « Débogage » : « Simuler les données non lues » (non
  enregistré) affiche les avertissements de lecture (hauts faits, titres,
  cadres, sources des ensembles) comme si rien n'avait été lu.
- R-376 Décompte de pièces d'un ensemble (liste et détail,
  `OutfitRows.PieceCount`) : les pièces sorties du total parce qu'elles sont
  au bahut (R-41) y comptent comme obtenues ; un ensemble terminé au bahut
  n'affiche plus « 0/0 ». La complétion (F5) ne change pas.
- R-377 Une ligne horizontale (même trait que R-370) sépare l'en-tête d'un
  onglet (barre d'outils et bandeau ; regroupement de la liste de souhaits)
  de son contenu.
- R-378 Les séparateurs (R-370, R-377) sont la ligne de fenêtre du jeu
  (`WindowA_Line`, celle sous le titre) ; la verticale est cette ligne
  tournée d'un quart de tour autour de son centre.
- R-379 Bandeau (remplace la disposition de R-372) : une seule ligne, la
  barre et « x / y » ; les avis passent sur la ligne de la barre d'outils, à
  droite des boutons (même ordre et mêmes couleurs, texte complet en
  infobulle). Plus de ligne vide entre la barre et le séparateur.
- R-380 Séparateurs (R-378) dans le récapitulatif, sous la barre globale, et
  dans la barre latérale, après la liste de souhaits. La barre latérale est
  faite de deux listes (récapitulatif et souhaits ; onglets) séparées par
  la ligne : le séparateur n'est jamais une entrée, ni sélectionnable ni
  survolable.

## F38. Style du jeu

- R-381 La fenêtre des filtres reste collée à la fenêtre principale quand
  celle-ci bouge, comme l'aperçu (R-363).
- R-382 Fenêtre des filtres : un bouton « Réinitialiser les filtres », à
  droite du titre « Filtres », fait la même chose que le bouton de la barre
  d'outils (R-278).
- R-383 Les fenêtres principale et d'aperçu n'ont plus de sous-titre (le nom
  du plugin n'y figure qu'une fois).
- R-384 Totaux « x / y » (bandeau, récapitulatif) dans la police de titre du
  jeu (TrumpGothic, 20).
- R-385 Barres de progression : la jauge du jeu (`Parameter_Gauge`, celle des
  barres d'incantation), en vert.
- R-386 En-têtes de groupe des listes (liste de souhaits, regroupements) :
  le style de catégorie du jeu (texte de catégorie, ligne du jeu dessous).
- R-387 Les titres de la fenêtre des filtres (Filtres, niveaux de cartes,
  Paramètres généraux, Sources) prennent le même style que R-386.
- R-388 Style des barres de progression (remplace R-385), choisi dans les
  paramètres (« Apparence ») parmi `BarStyles.All` : liste des tâches (vert,
  couleurs d'origine, or), jauge d'incantation (vive, sobre sans bordure),
  incantation de la liste de groupe (couleurs d'origine, vert). Chaque choix
  montre un échantillon ; le choix est enregistré et s'applique aussitôt à
  toutes les barres. Défaut : voir R-389.
- R-389 Style par défaut : liste des tâches, or (`BarStyles.Default`, en tête
  de `BarStyles.All`). L'ordre des valeurs de `BarStyle` ne change pas (elles
  sont enregistrées par numéro).
- R-390 Avertissements de lecture (`Notice.Warning` : liste du jeu non
  chargée, cadres jamais lus, sources d'ensembles non lues) : affichés à la
  place du contenu de l'onglet, en grand et centrés, avec un bouton
  « Afficher quand même » (pour la page, jusqu'à ce que l'avertissement
  disparaisse). Le bandeau ne montre plus que les autres avis
  (`DisplayRows.HeaderNotices` ; `DisplayRows.Warnings` pour le panneau).
- R-391 Plus de bouton « Afficher quand même » : tant que l'avertissement
  existe, le contenu reste masqué (R-390).
- R-392 Avertissements courts et génériques : « Ouvrez une fois <fenêtre>
  pour lire vos <éléments>. » (hauts faits, liste des titres, éditeur de
  portrait) ; ensembles : « À ouvrir une fois pour lire vos ensembles :
  <sources>. »
- R-393 Sous le message, un bouton ouvre la fenêtre du jeu qui charge les
  données : fenêtre des hauts faits (`AgentAchievement.Show`), liste des
  titres (agent `CharacterTitle`, `AgentInterface.Show`), éditeur de portrait
  de l'équipement en cours (`AgentBannerEditor.OpenForGearset`). Aucun pour
  les ensembles (coiffeuse, bahut et servants ne s'ouvrent que sur place).
  Exceptions de R-98, dans `ItemMenu.GameWindows`.
- R-394 Paramètres en sous-menus (onglets) : Général (notifications,
  ensembles, contenu 1.0), Apparence (styles de barre), Débogage.
- R-395 Récapitulatif : les titres « Par section » et « Par extension »
  prennent le style de catégorie de R-386 (interface native : remplacés par
  les onglets de R-2040).
- R-396 Le style de catégorie de R-386 est le style par défaut de tout titre
  de catégorie de l'interface native (`NativeSeparator.Category`) : listes,
  fenêtre des filtres, récapitulatif, paramètres.

## F39. Recommandations

```
Advice ::= ⟨objet, type, emplacements, collectable?, ensemble?, écoulement⟩
type   ::= Learn | CompleteOutfit | StoreArmoire | StoreDresser | Dispose
```
- R-400 Objets examinés : ceux de l'inventaire (sacs, arsenal, équipement
  porté), des sacoches et des servants (lus par F9 ; ids normalisés, R-21).
  La coiffeuse et le bahut ne sont pas examinés : ce sont des destinations.
  Emplacements d'un objet : ces sources qui le contiennent, dans cet ordre.
- R-401 Objet qui débloque un collectable (`UnlockItems`, tous les onglets) :
  non obtenu → `Learn` ; obtenu → `Dispose` ; état inconnu → rien.
- R-402 Sinon, pièce d'au moins un ensemble : si une de ses pièces est déjà
  obtenue ailleurs (`Registered`, `InArmoire`, `InDresser`, `InOtherSet`) →
  `Dispose`. Sinon, objet du bahut (`Cabinet`) → `StoreArmoire` ; sinon, si
  un ensemble qui la contient n'est pas terminé et a toutes ses pièces
  comptées possédées (aucune `Missing`) → `CompleteOutfit` ; sinon
  `StoreDresser`. L'ensemble indiqué : celui qui a le plus de pièces
  possédées (puis le plus petit identifiant), avec « possédées / total ».
- R-403 Autres objets : aucune recommandation.
- R-404 Écoulement (`Dispose`) : marché (échangeable), vente à un PNJ (prix de
  vente non nul), Grande Compagnie (équipement vert ou bleu) ; aucun → jeter.
- R-405 Onglet natif « Recommandations (n) » sous la liste de souhaits (n :
  nombre de recommandations, rien si 0). Groupes dans l'ordre des types
  (titres de catégorie, « titre (n) »), objets par nom ; chaque ligne :
  icône, nom, détail (emplacements · collectable ou ensemble · écoulement),
  infobulle et menu d'objet. Pas de colonne d'état.
- R-406 Sans personnage : message à la place de la liste. Sacoches ou
  servants jamais lus (R-85) : avertissement jaune « À ouvrir une fois pour
  les inclure : … » au-dessus de la liste, qui reste affichée (elle reste
  juste pour ce qui est lu).
- R-407 Sources examinées réglables, une case par source : sacs de
  l'inventaire, arsenal, équipement porté, sacoche chocobo, servants. Par
  défaut toutes sauf l'équipement porté. Un objet présent seulement dans des
  sources exclues n'a pas de recommandation ; les emplacements affichés ne
  citent que les sources examinées. La lecture distingue sacs (`inventory`),
  arsenal (`armory`) et équipement porté (`equipped`) ; pour les ensembles,
  l'inventaire reste leur union (F3 inchangé).
- R-408 Option « Ignorer les pièces utilisées par une classe » (désactivée
  par défaut) : un objet présent dans au moins un ensemble d'équipement
  enregistré (gearset, toutes classes) n'a alors pas de recommandation. Les
  ensembles d'équipement sont lus en lecture seule (clé de cache `gearsets`,
  ids normalisés) et n'entrent pas dans l'inventaire des ensembles (F3).
- R-409 L'équipement porté par les servants est lu à part de leur inventaire
  (clé `retainergear:<id>`). Option « Ignorer l'équipement porté par les
  servants » (désactivée par défaut) : la source « servants » n'examine
  alors que leur inventaire. Pour les ensembles (F3), les servants restent
  l'union des deux.
- R-410 Entête de l'onglet comme les autres (R-365, R-377, R-379) : barre
  d'outils (recherche, réinitialisation) puis bandeau, puis séparateur. La
  recherche garde les objets dont le nom ou le détail contient le texte
  (casse ignorée, espaces autour ignorés). R-411 : entête sur une seule
  ligne, sans bandeau ni nombre ; le séparateur suit la barre d'outils.
  Options de filtre : à venir.
- R-412 Un glyphe en début de ligne (flèche « amélioration » du jeu,
  `SeIconChar.Buff`, avec une infobulle) signale qu'appliquer la
  recommandation fait progresser la collection : objet à apprendre
  (`Learn`), ou pièce dont le rangement complète un ensemble non terminé
  dont toutes les pièces comptées sont possédées (`CompleteOutfit`, ou
  `StoreArmoire` dans ce cas). Jamais pour `Dispose` ni pour un simple
  `StoreDresser`.
- R-413 Détail des recommandations : chaque source commence par une
  majuscule (« Inventaire, Servants »).
- R-414 Pour un objet chez des servants, le détail les nomme : « Servants
  (Alice, Bob) », par ordre alphabétique (seulement ceux qui ont l'objet ;
  avec R-409, l'équipement porté est ignoré si l'option est active). Le nom
  est lu quand le servant est ouvert (`RetainerManager.GetActiveRetainer`)
  et gardé dans le cache avec ses objets (champ `label`, facultatif, même
  version du cache). Nom inconnu : « Servants » seul. Les messages
  (pas de personnage, sources non lues, rien à recommander) vont sur la ligne
  de la barre d'outils, en jaune pour un avertissement.

## F40. Page de démarrage et notifications

- R-420 Paramètres > Général : liste déroulante « Page à l'ouverture » :
  récapitulatif, liste de souhaits, recommandations, ensembles et chaque
  onglet de collectables. Par défaut le récapitulatif ; une page inconnue
  (onglet retiré) revient au récapitulatif.
- R-421 Paramètres > Notifications (sous-menu) : une ligne par type
  (ensembles, puis chaque onglet de collectables) avec deux listes
  déroulantes, le mode et le son. La liste défile (demande de l'utilisateur le
  2026-12-22). Les onglets d'information (R-724) n'y sont pas : rien ne s'y obtient.
- R-422 Modes : Aucune ; Message dans le chat, un choix par canal (messages
  système, écho, avis, urgent, dire, crier, hurler, groupe, alliance,
  compagnie libre, réseau des novices, linkshells 1 à 8, linkshells
  inter-mondes 1 à 8) ; Notification à l'écran (bandeau du jeu avec l'icône,
  comme pour les atmas) ; Notification Dalamud. Par défaut : Aucune.
- R-429 (remplacée par F178) Mode supplémentaire « Vignette d'objet à l'écran (comme les atmas) »
  : petite fenêtre sans titre en surcouche de l'interface (KamiToolKit),
  avec la case d'objet du jeu et son icône, le nom du plugin et le message ;
  elle apparaît en fondu, reste 5 s puis disparaît ; plusieurs vignettes
  s'empilent. Le mode « Notification à l'écran » devient « Bandeau à
  l'écran ». Ordre des modes : Aucune, chat par canal, bandeau, vignette,
  Dalamud ; les valeurs enregistrées ne changent pas.
- R-431 Entête des onglets : le total (« x / y », grande police) passe sur
  la première ligne, celle de la barre d'outils, aligné à droite ; les avis
  s'arrêtent avant lui. La barre de progression occupe toute la largeur de
  la seconde ligne.
- R-432 Paramètres > Apparence : case « Masquer les barres de progression
  dans les onglets » (désactivée par défaut). Cochée, l'entête des onglets
  tient sur une ligne (sans barre) et la liste remonte ; les pages sont
  reconstruites quand la case change. Le récapitulatif n'est pas concerné.
- R-433 Liste de souhaits : pas de colonne d'état (un souhait est toujours
  manquant, R-243).
- R-430 (remplacée par F178) La vignette (R-429) est désactivée : absente de la liste des modes,
  la surcouche n'est pas créée ; une vignette déjà enregistrée vaut
  « Aucune ». Le code est conservé pour plus tard (`NotifyChoices.CardEnabled`).
  À reprendre plus tard : la vignette des atmas du jeu est un cartouche beige
  arrondi, semi-transparent, vers le bas de l'écran : titre en majuscules sur
  bandeau sombre (« ATMA ACQUIRED »), puis icône de l'objet à gauche et nom
  en grand. Deux pistes : (1) retrouver l'élément d'interface du jeu qui
  l'affiche et voir s'il peut être appelé (nouvelle interaction, accord du
  joueur requis) ; (2) le reproduire avec KamiToolKit à partir du code
  conservé (texture du fond à identifier).
- R-423 Sons : Aucun, ou un des 16 sons de chat du jeu (<se.1> à <se.16>),
  joué avec la notification (rien avec le mode Aucune). R-428 : à côté de
  la liste des sons, un bouton fait entendre le son choisi (rien pour
  « Aucun »).
- R-424 Déclencheurs : ensemble complété (F27) ; collectable nouvellement
  obtenu dans un onglet (« Nouveau — <onglet> : <nom> »). Même règle que
  R-262/R-263 : la première observation lisible d'un personnage sert de
  référence, un état inconnu ne déclenche rien, l'observation continue même
  quand la notification est désactivée.
- R-425 Paramètres > Débogage : un bouton « Tester » par type, qui envoie la
  notification réglée pour ce type avec un exemple.
- R-426 Ancienne option : si l'ancienne case « message quand un ensemble est
  complété » était cochée et qu'aucun réglage n'existe pour les ensembles,
  le mode est « chat, messages système ».
- R-427 Exception à la lecture seule, à la demande du joueur : messages
  locaux dans le chat (tous canaux, rien n'est envoyé au serveur), bandeau à
  l'écran, notifications Dalamud et sons de chat, seulement depuis
  `Zenith.Services.Notifier`.

## F41. Vider la liste de souhaits, filtres des recommandations, libellés

- R-440 Liste de souhaits : un bouton « Tout supprimer » dans la barre
  d'outils, absent sans personnage ou quand la liste est vide. Il demande
  confirmation : la barre affiche « Supprimer les N souhaits de ce
  personnage ? » avec « Confirmer » et « Annuler ». Seul « Confirmer » vide
  la liste du personnage courant, puis l'enregistre. Quitter la page annule
  la demande.
- R-441 `Wishlist.Clear` retire toutes les entrées et renvoie leur nombre ;
  une liste déjà vide reste vide (0).
- R-442 Recommandations : un bouton de filtres ouvre la fenêtre de filtres
  (R-311), réduite à quatre listes :
  - Recommandation : Toutes, ou un type (R-405) ;
  - Catégorie : Toutes, « Pièces d'ensemble » (objets d'un ensemble), ou un
    type de collection débloqué par l'objet ;
  - Emplacement : Tous, ou une source (R-407) ;
  - Progression : Toutes, ou « Seulement celles qui font progresser » (R-412).
  Ni tri ni sources dans cette fenêtre. Les filtres ne sont pas enregistrés ;
  le bouton de réinitialisation remet la recherche et les filtres à zéro. Le
  nombre dans le titre de l'onglet compte toutes les recommandations.
- R-443 Un filtre vide garde tout ; les filtres se cumulent entre eux et avec
  la recherche. La liste « Catégorie » propose les catégories présentes
  dans les recommandations du moment (pièces d'ensemble d'abord, puis les
  types de collection dans un ordre fixe), plus celle qui est choisie,
  même si elle n'a plus de recommandation.
- R-444 Des recommandations existent mais aucune ne passe les filtres : le
  message « Aucune recommandation ne correspond aux filtres. »
- R-445 Paramètres > Général, de haut en bas :
  - Page de démarrage (R-420) ;
  - Tenues : « Compter les pièces au bahut comme acquises » (cochée =
    comptées ; même réglage que l'ancienne case « Ne pas compter », de sens
    inverse) ;
  - Filtres globaux : les cinq filtres de R-1110 ;
  - Recommandations (dans leur propre fenêtre depuis R-551), « Sources
    examinées » : Inventaire, Arsenal, Objets
    équipés, Sacoche chocobo, Servants, « Équipement de servant », « Pièces
    appartenant à des tenues ». Une case cochée est examinée. Les deux
    dernières reprennent, en sens inverse, les anciennes options « Ignorer… »
    (R-408, R-409) : le réglage enregistré ne change pas.
- R-446 Les styles de barre (R-388) portent un nom de thème, pas celui de
  l'endroit du jeu d'où ils viennent : Or (défaut), Émeraude, Classique, Jade,
  Mousse, Braise, Forêt.

## F42. La fenêtre native devient la seule fenêtre

- R-450 La fenêtre native (F28) est la fenêtre du plugin. Les fenêtres ImGui
  (fenêtre principale et configuration) sont désactivées : elles ne sont plus
  enregistrées ni dessinées. Leur code est conservé, derrière
  `ImGuiWindows.Enabled` (faux).
- R-451 `/zenith` (alias `/ctracker` et `/collectiontracker`) ouvre ou ferme la fenêtre
  native ; `/zenith config` l'ouvre sur les paramètres. L'ancien argument
  `native` reste accepté et fait comme `/zenith`. Un argument inconnu fait
  comme `/zenith`.
- R-452 Dans la liste des plugins de Dalamud, le bouton principal ouvre ou
  ferme la fenêtre native, le bouton des réglages l'ouvre sur les paramètres.
- R-453 Une section non native (R-270) ne s'ouvre plus dans la fenêtre ImGui
  tant qu'elle est désactivée : il ne se passe rien. Aujourd'hui toutes les
  sections sont natives.

## F43. Poissons et carnet d'exploration

- R-460 Deux nouveaux onglets, après les titres : « Poissons »
  (`CollectibleKind.Fish`) et « Carnet d'exploration »
  (`CollectibleKind.Vista`), ajoutés à la fin de l'énumération (enregistrée
  par numéro). Ils ont tout ce qu'ont les autres onglets : recherche, filtres
  par état, extension et source, souhaits, entête de progression,
  récapitulatif, page de démarrage, notifications.
- R-461 Poissons : les lignes de `FishParameter` présentes au carnet
  (`IsInLog`) avec un objet, numéros 1 à 19999 ; et les lignes de
  `SpearfishingItem` visibles (`IsVisible`) avec un objet, numéros 20000 à
  29999 (les « vieilles cartes », 30000 et plus, sont exclues). Nom et icône
  de l'objet. Les deux plages ne se chevauchent pas, donc le numéro de ligne
  sert d'identifiant. Ordre : pêche à la ligne, puis chasse sous-marine, par
  numéro.
- R-462 Source d'un poisson : catégorie « Pêche à la ligne » ou « Chasse
  sous-marine » (filtre par source), libellé « lieu · Niv. n ». Lieu : le
  lieu de pêche (`FishingSpot.PlaceName`) ou le carnet de chasse sous-marine
  (`SpearfishingNotebook.PlaceName`, désigné par la colonne
  `SpearfishingItem.TerritoryType`) ; niveau : `GatheringItemLevel`. Sans
  lieu, seul le niveau ; sans niveau, seul le lieu.
- R-463 Extension d'un poisson : celle de la zone (`TerritoryType.ExVersion`)
  du lieu ; sinon d'après le niveau (≤ 50 : ARR, 51–60 : Heavensward,
  61–70 : Stormblood, etc.).
- R-464 Lecture des poissons : par la passerelle `GameStateReader`, avec
  `PlayerState.Instance`, `IsLoaded`, `IsFishCaught` (numéro de
  `FishParameter`) et `IsSpearfishCaught` (numéro de `SpearfishingItem`, dont
  le jeu retire 20000). On ne lit un numéro que s'il tient dans le tableau de
  bits correspondant (`CaughtFish`, `CaughtSpearfish`), sinon il est considéré
  comme non pêché. État non chargé : rien n'est lu, le cache garde la
  dernière lecture (R-160).
- R-465 Carnet d'exploration : les lignes de `Adventure` avec un nom et une
  icône (`IconList`). Catégorie : la région de la zone (`Level` →
  `TerritoryType.PlaceNameRegion`, filtre par source) ; libellé « lieu ·
  émote · plage horaire » (heure d'Éorzéa « 8:00–11:59 » ; pas de plage
  pour 0–0 ni pour une heure invalide). Extension : celle de la zone
  (`TerritoryType.ExVersion`). Numéro affiché : le rang dans l'extension sur
  trois chiffres (001…), comme le carnet du jeu ; l'ordre du jeu trie par
  extension puis par rang.
- R-466 Lecture du carnet : `IUnlockState.IsAdventureComplete` de Dalamud
  (aucun nouveau membre du jeu).
- R-467 L'objet d'un poisson est son objet (infobulle et menu d'objet, R-302) ;
  un panorama n'a pas d'objet. Les recommandations (F39) ne changent pas.
- R-468 Liste autorisée de la passerelle (R-90), lectures pures :
  `PlayerState.Instance`, `PlayerState.IsLoaded`, `PlayerState.get_CaughtFish`,
  `PlayerState.get_CaughtSpearfish`, `PlayerState.IsFishCaught`,
  `PlayerState.IsSpearfishCaught`.

## F44. Bardes et mandats

- R-470 Ensembles : l'état `InOtherSet` s'affiche « Dans un autre ensemble »,
  sans suite (le texte était tronqué dans la colonne).
- R-471 Nouveaux onglets, à la fin de l'énumération `CollectibleKind`
  (enregistrée par nom et par numéro) : Bardes (`Barding`), Mandats (`Leve`),
  Donjons (`Dungeon`), Raids (`Raid`), Armes (`Weapon`), Outils (`Tool`). Ils ont tout ce
  qu'ont les autres onglets.
- R-472 Bardes : lignes de `BuddyEquip` avec un nom et une icône (corps, sinon
  tête, sinon jambes), lues par `IUnlockState.IsBuddyEquipUnlocked` ; sources
  et patchs de FFXIV Collect ; objet : `ItemAction` 1013, `Data[0]`.
- R-473 Mandats : lignes nommées de `Leve`, lues par
  `IUnlockState.IsLeveCompleted`. Catégorie (filtre par source) : le type de
  mandat (métier, mercenariat ou Grande Compagnie), clé anglaise. Libellé :
  « zone · Niv. n ». Extension et région : zone du maître des mandats. Ordre :
  niveau, puis numéro.
- R-474 Facettes : une liste déroulante de plus dans la fenêtre des filtres,
  non enregistrée, « Tous » par défaut. Un objet passe si toutes les facettes
  choisies le contiennent. Un choix qui n'existe plus vaut « Tous ». La
  remise à zéro des filtres les efface ; l'icône de filtre en tient compte.
- R-475 Facettes des mandats : région (ordre : extension, puis nom), Grande
  Compagnie (toutes les Grandes Compagnies, chacune des trois, hors Grande
  Compagnie), niveau (par dizaine).
- R-476 Tant qu'une facette est choisie, l'en-tête indique aussi l'avancement
  de cette sélection (« Sélection : x / y »), sans tenir compte de la
  recherche ni de l'état.
- R-477 Libellés d'état des activités (mandats, donjons, défis, raids) : « Fait »,
  « À faire » (mandats) ; donjons, défis et raids : « Débloqué » (débloqué, pas fait),
  « Verrouillé » (ni l'un ni l'autre).

## F45. Donjons et raids

- R-480 Lignes nommées de `ContentFinderCondition` liées à une instance
  (`ContentLinkType` = 1) : type 2 → donjons ; types 5 et 37 (chaotiques)
  → raids ; types 4 et 28 → défis (R-540). Identifiant : la ligne de `ContentFinderCondition`.
- R-481 Catégories des raids : normal, alliance, sadique, chaotique,
  d'après le type puis le début du nom anglais de `ContentUICategory`.
- R-482 « Débloqué » : `IUnlockState.IsInstanceContentUnlocked`. « Fait » :
  `UIState.IsInstanceContentCompleted`, ajouté à la liste autorisée de la
  passerelle (lecture pure, accord de l'utilisateur du 2026-12-22).
- R-483 Le cache des déblocages (F17) garde aussi les contenus débloqués
  (propriété facultative `available`, mêmes règles : fusion par union, un
  ancien fichier reste lisible). Fait implique débloqué.
- R-484 Filtres d'état : voir R-541. L'en-tête ne dit plus combien de contenus sont débloqués (demande de l'utilisateur
  le 2026-12-22).

## F46. Barre de progression personnalisée

- R-493 (remplace R-388, R-389, R-446) Les anciens styles sont retirés : il n'y a
  plus qu'une barre, celle-ci. Défaut : plate. Les paramètres montrent un aperçu
  dans un cadre, qui suit les réglages.
- R-494 Les images du sélecteur de couleur (dossier `Assets` de KamiToolKit) sont
  livrées à côté du plugin ; sans elles, il fonctionne mais ne se voit pas.
- R-490 (historique) Un style de plus, « Personnalisé » (`BarStyle.Custom`, ajouté à la
  fin) : forme, couleur de la barre et couleur du fond, enregistrées.
- R-491 Formes : plate, arrondie, biseautée, segmentée, fine. Elles sont
  dessinées avec des rectangles de couleur unie (`BarShapes.Layout`), sans
  texture. Pour une forme et une taille données, le nombre de rectangles ne
  dépend pas de la progression.
- I-490 Le remplissage reste dans la barre, sa surface croît avec la
  progression, est nulle à 0 et maximale à 1. Une valeur invalide vaut 0.
- R-492 Le choix d'une couleur se voit aussitôt ; annuler rend la précédente.

## F47. Armes, outils et reliques

- R-500 Séries : armes (zodiaque, anima, Eurêka, Garde-la-Reine, Manderville,
  fantômes) et outils (Lucis, Cielacier, resplendissants, merveilles,
  cosmiques). La liste vient de FFXIV Collect par l'outil hors ligne
  (`relics.json`) : par série, les objets rangés par étape puis par métier.
- R-501 Un objet de collection est une étape d'un métier (identifiant :
  l'objet).
- R-502 Une étape est obtenue si l'objet, ou celui d'une étape suivante du même
  métier et de la même série, est ou a été possédé (sacs, arsenal, équipement,
  sacoche, servants, coiffeuse, bahut, tenues), ou si un haut fait la prouve.
- R-503 Un haut fait partagé par plusieurs étapes prouve la dernière d'entre
  elles, donc aussi les précédentes. Les outils resplendissants n'en ont pas
  (le haut fait lié ne porte pas sur l'outil).
- R-504 L'inventaire n'est pris en compte que s'il est celui du personnage lu.
- R-505 (revue le 2026-12-23) Affichage : un titre par série (« n / total » étapes), une ligne par
  métier, du nom de la dernière étape atteinte, sinon de la première, avec son métier dans une colonne, une pastille par étape (● obtenue,
  ○ non) et l'état du métier : « Manquant », « En cours » ou « Terminé », sans
  décompte. Le détail des étapes est dans une
  fenêtre à part (R-670). Les filtres portent sur les étapes ; un métier sans étape retenue
  n'est pas affiché. Ordre : celui des séries et des métiers, quel que soit
  le tri choisi.
- R-506 Facettes : métier, niveau (par dizaine), limitées à ce que contient l'onglet.
- R-507 Récapitulatif : la ligne de la section compte toutes les armes ; le total
  global et les extensions ne comptent que les étapes de reliques (les 8 000
  autres armes écraseraient le reste).
- R-510 Deux onglets (demande de l'utilisateur) : Armes (avec les boucliers) et
  Outils (artisanat et récolte) : les objets nommés, avec icône, de main
  principale ou secondaire. Chacun a ses séries de reliques. Obtenue :
  possédée au moins une fois depuis que le plugin l'observe (R-502, R-504).
  Catégorie : armes, boucliers, outils d'artisanat, outils de récolte
  (d'après `ItemUICategory`) ; « Dated … » (1.0) : `Legacy`. Le métier vient de
  `ClassJobCategory`, sans la classe de base quand son métier est là.
- R-511 Extension d'une arme ordinaire : d'après son niveau d'équipement (comme
  R-463) ; une arme de mirage de niveau 1 compte donc dans la première.
- R-512 Chaque onglet a deux catégories, choisies par deux boutons placés dans la
  zone de contenu, sous l'en-tête et juste au-dessus de la liste : « Armes simples » ou
  « Outils simples » (par défaut, au tri et au regroupement choisis), et
  « Reliques » (R-505). L'en-tête, la sélection (R-476), les extensions et les
  sources proposées sont ceux de la catégorie affichée ; un filtre de source
  absent de cette catégorie est sans effet.
- R-513 Un souhait ouvert depuis la liste affiche la catégorie de l'objet, et
  ouvre la fenêtre de ses étapes (R-670) s'il s'agit d'une étape.

## F48. Ordre des onglets

- R-520 L'ordre des onglets de la barre latérale (ensembles et collections) est
  choisi par le joueur et enregistré ; Récapitulatif, Liste de souhaits et
  Recommandations restent en tête. Le récapitulatif par section et le choix de
  la page de démarrage suivent cet ordre.
- R-521 Un identifiant enregistré inconnu ou en double est ignoré. Un onglet
  absent de l'ordre enregistré (nouvelle version) se place juste après celui
  qui le précède par défaut.
- I-520 L'ordre affiché contient chaque onglet exactement une fois.
- R-522 Paramètres, « Onglets » : monter ou descendre chaque onglet d'une
  place ; un bouton rétablit l'ordre d'origine. Deux listes, chacune sous son
  titre : onglets de suivi, onglets d'information (R-724).

## F49. Ordre par défaut, regroupements, étapes

- R-530 Ordre par défaut des onglets (`Sections.DefaultOrder`) : équipement
  (ensembles, armes, outils), contenu (donjons, défis, raids, mandats), puis montures,
  mascottes, bardes, accessoires, lunettes, coiffures, emotes, rouleaux
  d'orchestrion, cartes, cadres de portrait, poissons, panoramas, magie bleue,
  bêtes, hauts faits et titres.
- R-531 Regroupements (fenêtre des filtres, un seul à la fois, non enregistré) :
  aucun, par extension, par état, et selon l'onglet : par classe ou métier
  (ensembles, armes, outils, mandats), par tranche de niveau (ensembles, armes,
  outils, donjons, défis, raids, mandats, poissons), par Grande Compagnie (mandats), par
  région (mandats, poissons, panoramas).
- R-532 Un élément de plusieurs groupes apparaît sous chacun ; un élément sans
  groupe va dans « Autres », en dernier. L'ordre interne est celui de la liste ;
  les groupes vides ne sont pas affichés. « Toutes les Grandes Compagnies » n'est
  pas un groupe.
- I-530 Un regroupement ne perd aucune ligne et n'en invente pas.
- R-533 Par état : en cours ou débloqué, puis manquant, puis obtenu.
- R-534 Reliques : par série (défaut), par extension (R-550), par état, par métier. Le compte d'un titre
  porte sur toutes les étapes du groupe, sauf par état (nombre de lignes).
- R-535 Le métier d'un ensemble est celui de la majorité de ses pièces ; une
  catégorie sans liste de métiers (« Toutes les classes »…) forme son propre
  groupe. Son niveau est le plus haut de ses pièces.
- R-536 Les pastilles d'une ligne de relique sont purement visuelles : ni infobulle, ni
  menu, ni clic propres ; la souris agit sur la ligne. Le détail est dans R-670.

## F50. Défis et filtres d'état

- R-540 Onglet Défis (`Trial`, à la fin de l'énumération) : missions de type 4
  (défis) et 28 (fatals, retirés de l'onglet Raids). Catégories : normal,
  extrême, irréel, fatal. Extrême : catégorie anglaise « High-end … » ; irréel :
  nom anglais contenant « (Unreal) ». Un défi sans catégorie (événements
  spéciaux du jeu) est ignoré, sauf s'il est irréel. Le jeu ne nomme que
  l'irréel du moment.
- R-541 (remplace R-484 pour les filtres) Donjons, défis, raids : « Tous »,
  « Verrouillé », « Débloqué » (pas encore fait), « Fait ». Plus de « À faire ».
- R-542 Reliques : « Tous », « Manquant », « En cours », « Terminé ». Le filtre
  porte sur la ligne entière, pas sur ses étapes ; leur fenêtre
  les montre toutes. Sans personnage connu, il est sans effet.
- R-543 Un état enregistré que la liste ne propose pas (ou plus) vaut « Tous ».
- I-540 Les filtres d'état proposés, « Tous » mis à part, partagent la liste :
  chaque ligne est sous un seul d'entre eux (hors « Restaurable »).

## F51. Reliques par extension, réglages des recommandations, outil de mission

- R-550 Reliques par extension : un titre par extension (« n / total » étapes),
  dans l'ordre des extensions, l'inconnue en dernier ; chaque ligne donne le
  métier et la série.
- R-551 (remplace la partie Recommandations de R-445) Les réglages propres aux
  recommandations (R-407 à R-409) quittent la page Paramètres pour une petite
  fenêtre, ouverte par l'engrenage de la page Recommandations. Une seule fenêtre
  annexe (filtres ou réglages) est ouverte à la fois.
- R-552 Menu d'un donjon, défi ou raid débloqué (fait ou non) : « Ouvrir dans
  l'outil de mission ». Rien si le contenu est verrouillé ou l'état inconnu.
  Appel : `AgentContentsFinder.OpenRegularDuty(id)`, qui ouvre la fenêtre du jeu
  sur le contenu, sans inscription. Exception de R-98 demandée par
  l'utilisateur le 2026-12-22, confinée à `ItemMenu`.

## F52. Quêtes et enchaînement

- R-560 Onglet Quêtes (`Quest`, à la fin de l'énumération, après les mandats dans
  l'ordre par défaut) : lignes nommées de `Quest` rangées dans le journal.
  Catégorie (filtre par source) : section du journal, clé anglaise. Libellé :
  « genre · Niv. n ». Ordre : celui du journal. État terminé :
  `IUnlockState.IsQuestCompleted`.
- R-561 Prérequis : `PreviousQuest` ; `PreviousQuestJoin` = 2, un seul suffit,
  sinon tous. Une quête absente du journal reste dans les enchaînements.
- R-562 États : « Terminée », « Disponible », « Verrouillée ». Disponible :
  prérequis faits, aucune quête incompatible faite (`QuestLock`), niveau
  atteint par une classe admise, Grande Compagnie du personnage, missions
  requises terminées. Une quête d'événement non faite est verrouillée. Calculé
  à chaque lecture, jamais gardé dans le cache.
- R-563 Les autres conditions (réputation) sont affichées dans l'infobulle,
  sans être vérifiées : la quête peut être « Disponible » à tort.
- R-564 L'avancement (en-tête, récapitulatif) ne compte ni les événements, ni
  les quêtes répétables, ni celles qu'un choix a rendues impossibles. Les
  quêtes ne comptent pas dans le total général.
- R-565 Fenêtre « Enchaînement », ouverte par un clic sur une quête ou par son
  menu : cinq quêtes, la quête choisie au milieu, deux avant et deux après ;
  près d'un bout de la chaîne, la fenêtre glisse pour en garder cinq. Un clic
  sur une quête la choisit ; « Retour » revient à la précédente.
- R-566 S'il y a plusieurs prérequis ou plusieurs suites, la ligne montre celle
  de la même histoire (genre, catégorie, puis section du journal), sinon la
  plus avancée (avant) ou celle qui mène le plus loin (après). Les autres sont
  comptées sur la ligne et nommées dans l'infobulle.
- R-567 Prérequis (`Quests.Needs`) : une liste numérotée, dans l'ordre où les faire :
  les quêtes demandées directement déjà faites, puis toutes celles qui restent, avec
  leur état et un bouton pour y aller. Le nombre de quêtes restantes la précède dès
  qu'il y en a deux. S'il suffit d'une quête parmi plusieurs, le titre le dit et les
  autres possibilités suivent, sans numéro (« Ou bien »). Sans personnage, ou si la
  quête est impossible, seules les quêtes demandées directement sont listées, sans
  numéro.
- R-568 Regroupement par catégorie du journal, sur demande. Dans cet onglet, les
  groupes sont repliés, s'ouvrent d'un clic, et donnent « faites / total » ;
  une recherche les ouvre tous.
- I-560 La fenêtre ne dépasse jamais cinq quêtes et en montre cinq dès que la
  chaîne en compte assez.

## F53. Donjons alternatifs, sans fond, raids de Bozja

- R-570 Onglet Donjons, en plus : donjons à embranchements (type 30, une ligne
  par série de `VVDData`, les autres versions étant nommées avec leur état dans
  l'infobulle ; nom sans le genre que le jeu y ajoute) et donjons sans fond (type 21, une ligne par donjon et non par
  tranche d'étages). Onglet Raids, en plus : Delubrum Reginae (normal, sadique ;
  type 29, `PublicContent`), Castrum Lacus Litore et le Dalriada
  (`DynamicEvent`). Une catégorie pour chacun de ces genres.
- R-571 « Fait » : à embranchements, version normale, `UIState.IsInstanceContentCompleted` ; Delubrum,
  `UIState.IsPublicContentCompleted`. Le client ne sait rien des donjons sans
  fond (il répond toujours « non terminé »), ni de Castrum et du Dalriada hors
  de la zone. Un donjon sans fond n'est donc jamais « Fait » et ne compte pas
  dans l'avancement. Castrum et le Dalriada sont faits quand la quête qui exige
  de les terminer l'est (69487, 69624).
- R-572 « Débloqué » : sans fond, la quête qui l'ouvre est terminée (le client
  répond toujours « débloqué ») ; Castrum et Dalriada, la quête qui précède la
  leur est terminée.
- R-573 Voies d'un donjon à embranchements : entrées de son carnet
  (`VVDNotebookSeries`), « Voies : x / y ». Trouvées :
  `PlayerState.CompletedVVDNotebookContents`, bit = entrée - 1. L'infobulle les
  nomme. « Fait » veut dire terminé au moins une fois, pas toutes les voies.
- R-574 Étages d'un donjon sans fond : « Étages : x / y », x étant le plus haut
  étage prouvé par un haut fait « Clear the Nth floor of … » (description
  anglaise), y le dernier. x peut donc être en retard sur la réalité, jamais en
  avance : l'infobulle dit d'où il vient.
- R-575 Ces contenus ne sont pas dans l'outil de mission : leur menu ne propose
  pas de l'ouvrir.
- R-576 `IsPublicContentCompleted` et `CompletedVVDNotebookContents` sont ajoutés
  à la liste autorisée de la passerelle (lectures pures).
- R-577 Donjons, défis et raids se regroupent aussi par type (leur catégorie).

## F54. Quêtes : doublons, types, couleurs

- R-580 Les quêtes de même nom et de même genre du journal sont les variantes
  d'une seule (ville ou classe de départ) : une ligne, terminée si l'une l'est,
  disponible si l'une l'est. Les prérequis sont ceux qu'elles partagent, sinon
  l'un d'entre eux.
- R-581 Choix exclusifs : les trois quêtes d'arrivée (65575 Gridania, 65643
  Limsa Lominsa, 66130 Ul'dah) et les variantes d'une même quête. Dès que l'une
  est faite, tout ce qui exige une autre devient impossible.
- R-582 Une quête impossible (R-581, `QuestLock`) n'est ni listée ni comptée. La
  fenêtre d'enchaînement le dit, et préfère les prérequis encore possibles.
  Une quête d'une autre Grande Compagnie que celle du personnage reste listée,
  sans être comptée.
- R-583 Type : épopée, chroniques, déblocage (quêtes bleues : `EventIconType` 8),
  annexe, tribus, classes et jobs, Grande Compagnie, événement. Filtre et
  regroupement.
- R-584 Couleur d'un groupe, d'après toutes ses quêtes quels que soient les
  filtres : vert, toutes celles qui comptent (R-564) sont terminées ; jaune, au
  moins une est disponible (une quête commencée l'est) ; rouge, aucune. Un groupe
  où rien ne compte est jugé sur toutes ses quêtes. Sans personnage : pas de
  couleur.
- I-580 Fusionner ne perd aucune quête : chaque quête du journal est la variante
  d'exactement une ligne.

## F55. Quêtes : Grandes Compagnies, extensions, événements

- R-590 Sont aussi les variantes d'une seule quête (R-580) celles dont le nom ne
  diffère que par la parenthèse finale et qui s'excluent : chacune interdit
  toutes les autres (`QuestLock`), ou chacune est propre à une Grande Compagnie
  différente. Leur genre peut différer. La ligne porte le nom sans parenthèse,
  sans Grande Compagnie ; son lieu dans le journal est ce qu'elles partagent.
- R-591 Les quêtes qui s'interdisent mutuellement sont un choix exclusif au sens
  de R-581 : la suite de celles qui n'ont pas été choisies disparaît aussi.
- R-592 Sources : l'épopée et les quêtes de peuples alliés sont séparées par
  extension, dans l'ordre ; les quêtes d'événement ont la catégorie commune
  `Event`, donc l'exclusion globale des événements s'y applique. De même pour le
  type (R-583).
- R-593 Une source enregistrée que l'onglet Quêtes ne propose plus est sans effet.
- R-594 Une liste revient en haut avant de recevoir ses lignes, sinon les zones
  cliquables sont calculées alors que tout est hors de vue.

## F56. Sources des quêtes : groupes

- R-600 Dans la fenêtre des filtres, les sources des quêtes sont rangées en
  groupes : épopée, peuples alliés (une ligne par extension). Les autres
  sources sont avant, hors groupe. Un groupe vide n'est pas montré.
- R-601 Un groupe a son propre choix, appliqué à toutes ses sources. Il montre
  leur choix commun, « … » quand elles diffèrent. Seules les sources dont le
  choix change sont modifiées.
- R-602 Ces lignes sont sur une seule colonne qui défile (remplace pour les
  quêtes les deux colonnes de R-313). Défiler referme la liste ouverte.
- R-603 Un clic sur le titre d'un groupe le déplie ou le replie ; replié au
  départ, non enregistré. La colonne est une liste virtuelle, comme celles des
  pages : elle ne dessine rien hors de sa hauteur, qui est fixe (celle des
  lignes visibles tous groupes repliés, au moins sept) ; au-delà, elle défile.
- R-604 La fenêtre des filtres a la hauteur exacte de son contenu, et n'en
  change pas.

## F57. Groupes repliables ailleurs, quête de déblocage

- R-610 Liste de souhaits et recommandations : un clic sur le titre d'un groupe
  le replie ou le déplie ; déplié au départ, non enregistré. Une recherche les
  ouvre tous.
- R-611 Quête qui débloque un donjon, un défi ou un raid, par ordre de
  priorité : sa condition de déblocage ; la quête dont c'est la récompense
  (`InstanceContentUnlock`) ; les quêtes dont le script la cite
  (`INSTANCEDUNGEON`), celles qui annoncent un nouveau contenu d'abord, puis la
  plus basse en niveau. Les anciennes versions, retirées du journal, sont
  ignorées.
- R-613 Contenu que le jeu ouvre par un PNJ, sans quête (versions sadiques,
  extrêmes et fatales, suite des raids de Bahamut) : la dernière quête
  préalable, présentée comme telle (« Voir la quête préalable »). Sadique :
  la quête connue du palier sadique, sinon la dernière du palier normal.
  « (Extreme) » : celle de la version normale. Raid normal : celle du raid
  précédent. Les autres (ballades du ménestrel, défis extrêmes ouverts après
  l'épopée, fatals, chaotique) suivent une table. Une quête désignée par le
  jeu n'est jamais remplacée. Aucun contenu actuel ne reste sans quête.
- R-612 Ligne qui a une telle quête, quel que soit son état : un bouton en fin
  de ligne (celui de R-307) ouvre l'onglet Quêtes sur elle et affiche son
  enchaînement (R-565). Même action dans le menu, seul accès depuis la liste de
  souhaits, où le bouton mène à l'onglet de l'objet. Un filtre par source qui
  cacherait la quête est retiré.

## F58. Fiche de la quête

- R-620 La fenêtre de R-565 a la hauteur de la fenêtre principale. Sous
  l'enchaînement, une fiche défilable sur la quête choisie, en trois pages
  choisies par des boutons (ceux de R-512) : Prérequis (conditions,
  quêtes requises), Informations (départ, nature), Récompenses (contenu débloqué,
  récompenses). Quêtes requises, conditions et récompenses disent « Aucune »
  quand elles sont vides ; les autres parties vides n'apparaissent pas.
- R-621 Conditions : niveau, job, Grande Compagnie, réputation, missions à
  terminer. Vert ou rouge selon le personnage pour le niveau, la compagnie et les
  missions, tant que la quête n'est pas terminée ; le reste est neutre.
- R-622 Départ : PNJ et zone, sans coordonnées (R-706).
  Un bouton flèche au bout du lieu ouvre la carte du jeu et y pose le repère.
- R-623 Récompenses : expérience, gils, monnaies, objets donnés puis au choix,
  emote, action. Un objet propre à un job porte le nom de ce job
  (`QuestClassJobReward`). `ClassJobUnlock`, la classe de départ liée à la
  quête, n'est pas une récompense. Une récompense suivie par le plugin montre son état et un
  bouton vers son onglet ; de même pour un contenu débloqué (R-611, quêtes
  préalables de R-613 exclues) ou à terminer.
- R-624 Expérience : `ExpFactor * ScaledQuestXP * QuestExpModifier / 100`, ligne
  `ParamGrow` du niveau de la quête plus `QuestLevelOffset`. Pour une quête
  répétable, le niveau est précisé.
- R-625 Quête à plusieurs versions (R-580) : la fiche montre la version faite,
  sinon celle de la Grande Compagnie du personnage, sinon la première.
- R-627 La page choisie est gardée d'une quête à l'autre, non enregistrée. Les
  lignes sont inertes : ni surbrillance, ni clic gauche. Seuls leurs boutons
  flèche réagissent, et le clic droit sur une récompense (R-630).
- R-628 Une récompense qui est un objet ou une action montre l'infobulle du jeu
  correspondante. Aucune autre ligne n'en a.
- R-629 Une pièce d'armure est suivie par l'onglet Armures (F59) : son état, et un
  bouton vers sa ligne.
- R-630 Clic droit sur une récompense : le menu de R-326 pour un objet, sinon
  « Copier le nom », sans la quantité. Ce menu gagne partout « Comparer », après
  « Essayer », pour une arme, une armure ou un accessoire (`EquipSlotCategory`,
  cristaux de job exclus).
- R-626 Exception demandée par l'utilisateur le 2026-12-22 :
  `IGameGui.OpenMapWithMapLink`, dans la seule classe
  `Zenith.Services.QuestMap`, sur un clic. Aucun autre membre
  d'`IGameGui` n'est utilisé.

## F59. Armures

- R-640 Onglet Armures (`Armour`, à la fin de l'énumération, après les tenues dans
  l'ordre par défaut) : les objets nommés, avec icône, portés à la tête, au torse,
  aux mains, aux jambes, aux pieds, aux oreilles, au cou, aux poignets ou aux
  doigts. L'onglet des ensembles s'appelle « Tenues » en français.
- R-641 Type : l'emplacement, dans une colonne après le nom, un filtre et un
  regroupement, dans l'ordre du jeu. Un vêtement qui en cache d'autres a le type de
  l'emplacement qu'il occupe.
- R-642 Obtenue comme une arme (R-502, R-504, R-510), ou enregistrée dans un ensemble
  de la coiffeuse. Sources : armures, accessoires, `Legacy` ; niveaux, extension et
  facettes métier et niveau comme F47.
- R-643 Ni le total global ni les extensions du récapitulatif ne comptent les
  armures (comme R-507) ; la ligne de la section, si.
- R-644 Une pièce d'un ensemble a en bout de ligne un bouton, et dans son menu une
  entrée, vers son premier ensemble. Son souhait est celui de la pièce de la
  tenue (R-303) : un objet n'est jamais souhaité deux fois.
- R-645 Notification : la première lecture non vide sert de référence, sans rafale.
- R-647 Filtre « Tenue » : les pièces d'une tenue, ou celles d'aucune. Ce n'est pas un
  regroupement.
- R-648 Une colonne que le regroupement répète disparaît : le type (par type), l'état
  (par état, dans tous les onglets). L'état reste pour les reliques, dont les
  étapes dépliées ont chacune le leur.
- R-646 Ascenseur des listes : poignée d'au moins 32 px. La course et la position
  défilée ne changent pas.

## F60. Artisanat

- R-650 Onglet Artisanat (`Craft`, à la fin de l'énumération, après les outils dans
  l'ordre par défaut) : une ligne par recette dont l'objet a un nom et une icône.
- R-651 Suivie : recette d'identifiant inférieur à 30 000, les seules dont le jeu
  retient la réalisation. L'état vient de `QuestManager.IsRecipeComplete` (lecture
  seule, accordée le 2026-12-22), seulement quand le personnage est chargé.
- R-652 États : « Fabriqué », « À fabriquer », « Non suivi ». Une recette non suivie
  n'est jamais « à fabriquer » et n'entre dans aucun total (section, sélection,
  extensions, global). Un filtre d'état par valeur.
- R-653 Sources : carnet, livres de maître (avec le nom du livre), exploration
  cosmique, objets collectionnables, autres ; puis niveau et étoiles.
- R-654 Colonne du métier, masquée par le regroupement par métier (R-648). Filtres et
  regroupements : métier, type d'objet, niveau. Toutes les armes sont un seul type
  d'objet, tous les outils aussi.
- R-655 Extension : le patch de la recette, sinon son niveau.
- R-656 L'info-bulle et le menu sont ceux de l'objet produit. Notification : comme R-645.
- I-650 Fabriquées + à fabriquer + non suivies = toutes ; total = suivies.

## F61. Armures reliques

- R-665 Tranches de niveau (toutes les listes) : quand le plus haut niveau commence une
  tranche, elle porte ce seul niveau (« 100 », pas « 100–109 »).

- R-660 L'onglet Armures a deux catégories (comme R-512) : armures simples et reliques.
  Huit séries, dans l'ordre : Eurêka, élémentaires, idéalistes, bozjiennes, verdict des
  Juges, Gunnhildr, naufragé du croissant, vision fantomatique. GARO n'en est pas une.
- R-661 Une ligne par pièce, avec son type, nommée d'après la dernière étape atteinte, sinon
  la première ; ses étapes sont ses versions améliorées (+1, +2, Anemos, améliorée…).
  Série à une étape : une ligne, un point.
- R-662 Données : les types d'une même série FFXIV Collect sont mis bout à bout. Le
  générateur refuse des types de tailles différentes ou incomplets.
- R-663 Posséder une étape prouve les précédentes de la même pièce (R-502), jamais une autre.
- R-664 Regroupement par métier : tous les métiers de la pièce, dans un seul titre. Les
  liens vers la tenue sont dans la fenêtre des étapes, pas sur la ligne de la pièce.
- I-660 Armures simples + reliques = toutes les armures ; armes et outils inchangés.

## F62. Fenêtre des étapes

- R-670 Armes, outils et armures reliques : un clic sur une ligne ouvre, à côté de la
  fenêtre principale, la fenêtre « Étapes » : un titre (série, métier ou pièce,
  « n / total »), puis toutes les étapes dans l'ordre, quels que soient les filtres,
  avec souhait, infobulle, menu, état et rang. Un autre clic la remplit à nouveau.
- R-671 Elle suit ce que le personnage obtient et les souhaits. Elle prend la place des
  filtres et de la fiche de quête, et se ferme comme eux au changement d'onglet.
- R-672 Une relique à une seule étape n'a pas de fenêtre : sa ligne ne réagit pas au clic et
  porte elle-même le souhait et, pour une armure, le lien vers la tenue.
- I-670 La liste n'a jamais plus d'une ligne par métier ou par pièce.

## F63. Butin des instances

- R-680 Un clic sur un donjon, un défi ou un raid ouvre, à côté de la fenêtre
  principale, la fenêtre « Butin » : le nom de l'instance, le nombre d'objets obtenus
  parmi ceux que le plugin suit, puis les objets par boss dans l'ordre des combats,
  ceux des coffres du parcours, enfin ceux dont la provenance exacte est inconnue. Un
  autre clic la remplit à nouveau. Mêmes règles d'ouverture et de fermeture que R-671.
- R-681 Chaque objet a son infobulle, son menu et, s'il est suivi par le plugin, son
  état et un bouton vers son onglet (R-629). Dans une partie : objets de collection,
  puis équipement, puis le reste ; un objet n'y figure qu'une fois.
- R-682 Données : `loot.json`, tiré de LuminaSupplemental hors jeu (« --loot »), livré
  avec le plugin ; aucune requête en jeu. Ni quantité ni taux. S'il n'y a qu'un
  combat, ses coffres sont ceux du boss. Une instance sans donnée le dit.
- R-683 Un donjon sans fond réunit le butin de tous ses étages, un donjon à
  embranchements celui de ses versions.
- I-680 Chaque objet connu d'une instance est dans sa fenêtre, et aucun autre.

## F64. Provenance des objets

- R-690 `supplement.json`, tiré de LuminaSupplemental hors jeu (« --loot ») : contenu des
  coffres et sachets, raffinage, jardinage, butin et lieux des monstres, objets des ALÉAS,
  boutique en ligne, objets retirés du jeu. Le reste vient des fichiers du jeu. Teamcraft
  n'est plus utilisé : la boutique et le patch des objets viennent de la même source.
- R-691 Armes, outils et armures : filtre « Provenance » (instance, coffre à ouvrir, aléa,
  artisanat, récolte, pêche, monstre, raffinage, jardinage, marchand, échange, Grande
  Compagnie, quête, boutique en ligne, inconnue). Une pièce peut en avoir plusieurs ; celle
  d'un coffre trouvé en instance compte aussi pour l'instance. Un objet retiré du jeu est
  rangé avec les objets désuets.
- R-692 Un monstre est situé, dans chaque zone, à son point d'apparition le plus central.
- R-693 Fenêtre « Détails » (celle de F63) : une page par instance, aléa, coffre, objet ou
  recette ; ses flèches vont d'une page à l'autre, « Retour » revient à la précédente.
- R-694 Un clic sur une arme, un outil ou une armure (hors relique à étapes, R-670) montre
  toutes ses provenances, par genre, quinze lignes au plus par genre. Une relique à une seule
  étape aussi (complète R-672). Un marchand est situé quand les fichiers du jeu le permettent.
- R-695 Un clic sur une recette montre son métier et ses ingrédients, chacun sur une ligne :
  quantité, nom, flèche vers la page de l'objet, qui seule donne sa provenance (R-694, demande de
  l'utilisateur le 2026-12-22). Les cristaux viennent en dernier.
- R-698 Dans un butin, un coffre montre combien de ses objets suivis sont obtenus et sa
  flèche ouvre son contenu. Le décompte de l'instance inclut ce contenu, sans doublon.
- R-699 Tout ce dont la position est connue s'ouvre sur la carte du jeu, d'un clic sur une flèche
  (demande de l'utilisateur le 2026-12-22, qui étend R-626 ; même classe, même appel) :
  monstre, marchand, lieu de récolte ou de pêche dans une provenance ou une recette, lieu d'un
  ALÉA. Dans les onglets ALÉAS, Poissons et Carnet d'exploration, la flèche est en fin de
  ligne et l'action est aussi dans le menu. Position inconnue : pas de flèche. Une zone
  sans carte (donjon sans fond) est nommée, sans coordonnées.
- I-699 Une coordonnée lue sur la carte, ramenée au monde puis relue, reste la même à 0,1 près.
- I-690 Toute provenance connue est affichée ou comptée.

## F65. ALÉAS

- R-696 Onglet « ALÉAS » (`Fate`, à la fin de l'énumération, après les raids) : ceux dont un
  butin est connu, par extension, zone et niveau. Filtres : région,
  niveau, objet donné. Leur lieu est lu dans les fichiers de zone du jeu.
- R-697 Ils n'ont pas d'état : ni colonne, ni filtre, ni regroupement d'état, ni ligne au
  récapitulatif ; ils ne comptent dans aucun total. Un clic montre leur butin.

## F66. Récompenses des mandats

- R-700 Un clic sur un mandat ouvre la fenêtre « Détails » : niveau et métier, PNJ et lieu, départ,
  objets à livrer, puis les récompenses : expérience et gils d'abord, ensuite chaque lot possible avec sa
  probabilité.
  Une expérience ou un montant de gils nul est absent, comme un lot vide. Rien de connu : « Aucune connue » (le
  jeu calcule l'expérience de certains mandats).
  Tout vient des feuilles du jeu, lues à l'affichage.
- R-701 Un objet à livrer mène à sa provenance (R-694). Un objet de haute qualité porte le symbole du jeu.
- R-702 « Mandat » est une provenance (R-691) : elle nomme le mandat et son niveau, et mène à sa page.
- R-703 Un montant en gils n'écrit pas le mot (demande de l'utilisateur le 2026-12-22) : l'icône du jeu
  quand il est seul sur sa ligne (récompenses de quête et de mandat), le symbole de la police au milieu
  d'un texte (prix des marchands).
- R-704 La flèche de carte (R-699) d'un mandat, dans son onglet, mène au PNJ qui le donne.
- R-705 Un marchand est écrit « nom, zone », un monstre « nom · zone », sans coordonnées : leur flèche de carte suffit (demande
  de l'utilisateur le 2026-12-22).
- R-706 Aucun texte ne donne de coordonnées (demande de l'utilisateur le 2026-12-22) : la flèche de carte suffit.
  Celles des sources communautaires (magie bleue, bêtes) sont retirées du texte et deviennent un lieu : flèche en
  fin de ligne vers le premier, et un clic sur la ligne montre toutes les sources, chacune avec sa flèche.
- R-708 Une vente ou un échange dont le vendeur est inconnu n'est pas affiché quand le même a un vendeur connu ;
  sinon la ligne dit « vendeur inconnu ». Jamais un prix seul.
- R-707 Une quantité (« 7x ») précède le nom de l'objet, dans sa propre colonne alignée à droite (demande de l'utilisateur
  le 2026-12-22). La colonne existe pour toute une énumération (ingrédients, objets à livrer, lots d'un
  mandat, récompenses d'une quête) dès qu'une quantité y dépasse 1 ; une quantité inconnue y est vide.
  Dans un texte (prix d'un échange), le nombre précède aussi le nom.
- I-700 Tout objet d'un lot est affiché une fois par lot, sous la probabilité de son lot.

## F67. Détail d'une recette

- R-710 La page d'une recette (R-695) donne aussi difficulté, solidité et qualité : la valeur du niveau de
  recette multipliée par le pourcentage de la recette, comme dans le carnet du jeu. Une recette qui
  s'adapte au niveau du joueur précise le niveau de ces valeurs.
- R-711 « Possédés » : exemplaires de l'objet fabriqué dans les sacs, les cristaux, l'arsenal et l'équipement
  porté, toutes qualités confondues. « Réalisables » : nombre de synthèses possibles avec les seuls sacs et
  cristaux. Sans personnage : « ? ». Ces nombres suivent l'inventaire pendant que la page est ouverte
  (une lecture par seconde au plus).
- R-712 « Conditions » : livre, quête, habileté, contrôle, qualité, équipement, état et spécialiste requis,
  quand la recette en a. Le niveau du métier, le livre et la quête sont verts ou rouges selon le personnage.
  Aucune condition : pas de titre.
- R-713 Lecture ajoutée à la liste blanche (demande de l'utilisateur le 2026-12-22) : `InventoryItem.Quantity`.
- I-710 Avec les réalisables, les ingrédients suffisent ; avec une synthèse de plus, il en manque.

## F68. Onglets d'information : les objets

- R-720 Huit onglets se partagent, par type du jeu, les objets nommés absents des onglets de suivi (demande de
  l'utilisateur le 2026-12-22) : matériaux, consommables, mobilier, matérias, teintures, jardinage, aéronefs et
  sous-marins, autres objets (dont les appâts). Absents : ce qui débloque une collection, armes, outils,
  armures, produits de la pêche (R-755), tenues et leurs pièces. Un objet fabriqué y est (Artisanat suit sa recette, pas
  lui). Les objets clés, d'une autre feuille du jeu, n'y sont pas.
- R-721 Ils n'ont pas d'état (R-697). Chaque ligne donne le type de l'objet et ses genres de provenance ; filtre
  et regroupement par type quand l'onglet en a plusieurs, filtre par provenance (R-691).
- R-722 Un clic ouvre la page de l'objet (R-694) ; le menu est celui d'un objet.
- R-723 Les objets désuets (type du jeu « Objet désuet », ou retirés du jeu) ont leur propre source, exclue par
  défaut ; ce type n'est pas proposé dans le filtre par type. Le joueur peut la montrer, et son choix est gardé ; « Réinitialiser » l'exclut de nouveau. Le filtre
  n'est signalé actif que s'il diffère de ce défaut.
- R-724 Les onglets d'information (ALÉAS et objets) sont après ceux de suivi, sous un séparateur qui ne se
  choisit pas. L'ordre du joueur (R-520) vaut dans chaque groupe ; aucun onglet ne change de groupe.
- R-725 La flèche qui mène à la page d'un objet (ingrédient, livre ou équipement d'une recette, objet d'un mandat…)
  l'ouvre aussi dans son onglet (R-307), sans fermer les détails ni leur « Retour » (demande de l'utilisateur le
  2026-12-22). Un onglet de suivi passe avant un onglet d'information ; Artisanat n'est jamais l'onglet d'un
  objet. Un objet sans onglet ne montre que sa page. « Retour » ne change pas l'onglet affiché.
- R-726 La page d'un objet a deux catégories-boutons (demande de l'utilisateur le 2026-12-22) : « Sources » (R-694)
  et « Utilisations ». Le choix reste d'un objet à l'autre tant que la fenêtre n'est pas recréée ; les autres
  pages n'ont pas ces boutons.
- R-727 Utilisations, par genre, d'après les fichiers du jeu et `supplement.json` : ce que l'objet débloque, contient,
  recettes, atelier de compagnie, mandats, livraisons à la Grande Compagnie et aux PNJ, collectionnables, échanges,
  éthérolyse, jardinage. Une quantité est celle de l'objet demandé (R-707). Une recette ou un mandat mène à sa
  page, le reste à la page de l'objet obtenu, un PNJ à la carte. Deux cents lignes au plus par genre. Sinon
  « Aucune utilisation connue » : le jeu ne dit pas quelles quêtes demandent un objet.
- I-720 Un objet est dans un seul onglet d'information, et jamais dans un onglet de suivi en plus (sauf sa recette).
- I-724 Ranger par groupe garde chaque onglet une fois et l'ordre dans chaque groupe.

## F71. Page d'un poisson

- R-730 Un clic sur un poisson ouvre sa page (demande de l'utilisateur le 2026-12-22) : trois
  catégories-boutons (R-735).
- R-731 Conditions : livre de folklore (vert ou rouge selon qu'il est lu, neutre sans personnage), heures d'Éorzéa,
  météo, météo précédente, moment du voyage en haute mer s'il n'est pas indifférent. Sans aucune :
  « Aucune condition connue ». Une restriction de météo que le jeu signale sans que la source la donne est dite « non précisée ».
- R-732 Méthode à la ligne : appât, puis chaque poisson à remettre à l'eau, dans l'ordre ; touche, ferrage, techniques.
  Au harpon : taille et vitesse. Les noms des actions et des météos viennent du jeu. Un poisson absent de la source est
  dit « Méthode inconnue ».
- R-733 Poissons à prendre avant : quantité (R-707), durée de l'instinct du pêcheur, et ceux d'un même point de pêche.
  Chaque poisson mène à sa page, chaque appât à sa page d'objet.
- R-734 Données : `fishing.json`, extrait hors jeu de GatherBuddy (Apache-2.0) par `DataGen --fish` ; aucune requête en jeu.
  Les poissons des missions cosmiques, absents du carnet, n'y sont pas. Un fichier illisible donne une liste vide.
- R-735 « Méthode » : conditions, méthode, poissons à prendre avant. « Sources » : ses lieux de pêche et ses autres
  provenances (R-694). « Utilisations » : R-727. Le choix reste d'un poisson à l'autre, à part de celui des objets (R-726).
- R-738 Sous les catégories-boutons d'un poisson ou d'un objet, son nom n'est pas répété : le titre de la fenêtre le
  donne (demande de l'utilisateur le 2026-12-22).
- R-736 Partout, la flèche d'un objet qui est un poisson du carnet ouvre cette page.
- R-737 Utilisations ajoutées à R-727, pour les poissons comme pour les appâts : les poissons qu'il permet de prendre
  comme appât direct (« Appât pour ») ; ceux qui demandent de l'avoir pêché avant, avec la quantité ; l'aquarium, avec
  son eau et la taille qu'il faut.
- I-730 Une chaîne d'appâts ne contient jamais deux fois le même poisson, ni le poisson cherché.

## F72. Recyclage et éthérolyse

- R-740 « Recyclage » et « Éthérolyse » sont deux catégories-boutons des pages d'objets et de poissons (demande de
  l'utilisateur le 2026-12-22), présentes seulement quand elles ont un contenu. D'abord tous les résultats connus de
  l'objet, du plus au moins probable : quantité, nom, chance. Leur titre donne, pour le recyclage, le métier et le
  niveau d'objet. Sans résultat connu, la page le dit.
- R-741 Ensuite, tous les objets qui donnent celui-ci, avec la chance ; pour le recyclage, en sections par métier puis par
  niveau d'objet (demande de l'utilisateur le 2026-12-22). « Sources » les nomme aussi, du plus au moins probable, quinze
  au plus par genre (demande de l'utilisateur le 2026-12-22) ; « Utilisations » ne répète pas les résultats.
- R-744 Un bouton choisi qui manque à l'objet suivant laisse voir la première catégorie de celui-ci ; le choix revient
  avec un objet qui l'a.
- R-742 Une chance d'au moins 10 % est arrondie à l'unité, sinon au dixième ; inconnue, elle n'est pas écrite. Une
  quantité inconnue laisse sa colonne vide. Ce sont des relevés de joueurs, pas des valeurs du jeu.
- R-743 Données : `salvage.json`, extrait hors jeu de LuminaSupplemental par `DataGen --loot`. Seuls comptent les objets que le
  jeu dit recyclables ou éthérolysables. Un fichier illisible donne une liste vide.

## F73. Listes et catégories des détails

Demandes de l'utilisateur le 2026-12-22.

- R-750 Dans les fenêtres de détails et de quête, un clic n'importe où sur une ligne qui mène ailleurs (page, quête, onglet)
  y va ; elle s'éclaire au survol. Une ligne qui ne mène nulle part ne réagit pas. Le bouton de fin de ligne, une loupe,
  est réservé à la carte. De même dans la liste de souhaits. Dans les autres onglets, le clic ouvre déjà les détails :
  la flèche y reste pour la quête de déblocage ou la tenue, la loupe pour la carte.
- R-751 Le butin d'une instance est réparti en catégories-boutons : un boss chacune, puis « Coffres » et « Ailleurs ». Le nom
  du boss est au-dessus de son butin. Le décompte est celui de l'instance entière. La première catégorie est choisie à
  l'ouverture ; « Retour » retrouve celle qu'on a quittée.
- R-752 Avec un seul boss, ou une seule partie, ni bouton ni section : une seule liste, où chaque objet est une fois.
- R-753 « Utilisations » n'est proposé que si l'objet en a de connues, et jamais pour le mobilier, les teintures, les
  matérias (les démi-matérias si) ni les pièces d'aéronefs et de sous-marins. Un bouton seul n'est pas montré.
- R-755 L'onglet « Pêche » (ex-« Poissons ») réunit les poissons du carnet et les autres produits de la pêche. Ceux-ci, source
  « Hors du carnet », sont « Non suivis » : le jeu ne dit pas s'ils ont été pris. Ils ne comptent dans aucun total.
  Leur numéro de ligne est celui de l'objet plus 1 000 000 ; leur page est celle d'un objet.
- R-756 L'ancien onglet « Pêche et appâts » reste nommé dans l'énumération, car les réglages enregistrés le citent, mais
  n'est plus un onglet.
- R-757 Une carte Triple Triade gagnée contre un PNJ a une loupe vers celui-ci, d'après les récompenses de la feuille
  `TripleTriad`. S'ils sont plusieurs : le premier nommé dans les sources dont le lieu est connu.
- I-750 Répartir le butin en catégories ne perd ni n'ajoute aucun objet.

## F74. Onglet « Monstres »

- R-760 Onglet d'information (demande de l'utilisateur le 2026-12-22), après les ALÉAS : tous les noms de `BNpcName`, un nom par
  ligne quelle que soit la casse. Aucune donnée ajoutée : feuilles du jeu, `supplement.json` et `loot.json` déjà livrés.
- R-761 Sources : chasse de rang S, A ou B (`NotoriousMonster`), contrat de chasse (`MobHuntTarget`), carnet de chasse
  (`MonsterNoteTarget`), boss d'instance, monstre dont un lieu ou un butin est connu ; sinon « Nom seul », exclu par
  défaut (R-723) : le jeu n'y distingue pas les monstres des alliés ou des objets de combat.
- R-762 Chaque ligne donne ses zones, sinon ses instances. Filtres : source, extension, région. Une loupe quand un lieu
  précis est connu.
- R-763 Un clic montre ses genres, ses lieux, ses instances et son butin connu, chacun menant à sa page ou à la carte.
  Dans les sources d'un objet, un monstre mène à cette page.
- I-760 Chaque nom non vide est sur une ligne et une seule ; chaque numéro du jeu mène à la ligne de son nom.

## F75. Détails : seulement ce qui est utile

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-621, R-680, R-691, R-694, R-708, R-731 à R-735, R-738, R-740, R-753 et R-763.

- R-770 La fiche commence par une grande icône et, à sa droite, le nom centré en hauteur ; ils ne défilent pas. Un objet a son infobulle et
  son menu. Sans icône, le nom prend toute la largeur. Le nom n'est écrit nulle part ailleurs dans la fiche :
  une recette n'a pas de ligne « Produit », sa quantité est devant le nom (« 3x … », rien pour un seul) et un clic sur l'en-tête mène à
  la fiche de l'objet, comme pour l'atelier. La fenêtre principale suit les
  pages ouvertes par un lien comme par « Retour ».
- R-771 Une information inconnue n'est pas écrite, et une section vide n'a pas de titre. Un filtre ou un groupe garde son nom.
- R-772 Un élément sans rien à montrer n'ouvre pas la fenêtre de détails, et la ferme si elle montrait autre chose. Fermer la fenêtre
  principale ferme toutes les autres.
- R-773 Les catégories vides sont grisées, pas masquées, dans les détails comme dans la fenêtre d'une quête. Un butin en une seule
  liste (R-752) reste sans catégorie. Un choix grisé laisse voir la première catégorie qui a un contenu.
- R-774 Un poisson a en tête de fiche, au-dessus des boutons et sans défiler avec eux : conditions, méthode, lieux de pêche, puis les poissons à
  prendre avant. Ses boutons : Utilisations, Recyclage, Éthérolyse. Au-delà de la moitié de la fenêtre, cette partie défile.
- R-775 Un monstre a trois catégories : lieux d'apparition, instances, butin ; son type est au-dessus.
- R-776 Une livraison à la Grande Compagnie dit le métier et son niveau, la quantité, l'expérience et les sceaux.
- R-777 Les matérias et les teintures sont, à l'ouverture, groupées par provenance ; un objet est dans chacune des siennes.
- R-778 Une ligne qui n'a que la carte à offrir n'est ni éclairée, ni sélectionnable, ni sous un curseur en forme de main.
- I-770 Griser des catégories n'en perd aucune.

## F76. Atelier de compagnie

- R-780 Ce que l'atelier construit (aéronefs, sous-marins, façades, tours éthérées) a l'atelier pour provenance ; la ligne mène à
  la recette : le plan et ce qu'il demande, puis les matériaux de chaque phase, en quantité totale (`CompanyCraftSequence`).
- R-781 Une pièce d'aéronef ou de sous-marin donne en tête de fiche son rang, ses cinq performances, sa capacité et ses matériaux de
  réparation (`AirshipExplorationPart`, `SubmarinePart`), sous les noms du jeu.

## F27. Notification d'ensemble complété

```
Observation ::= ⟨personnage: ℕ, options: ProgressOptions, lisible: Bool, complets: {SetId}⟩
```
- R-260 Option, désactivée par défaut : afficher un message dans le journal de
  discussion quand un ensemble devient `Complete` (toutes ses pièces à la
  coiffeuse mirage ou, selon F3, au bahut personnel).
- R-261 Une observation est lisible si la possession est connue pour la
  coiffeuse et, quand le bahut compte (F3), pour le bahut (`UnknownSources`,
  R-85). Personnage 0 : observation ignorée.
- R-262 Référence : la dernière observation lisible du même personnage avec
  les mêmes options. Une observation lisible sans référence (premier
  chargement, changement de personnage ou d'options) devient la référence et
  ne notifie rien. Une observation non lisible est ignorée (la référence est
  conservée).
- R-263 Notifiés : les ensembles complets dans l'observation et pas dans la
  référence, par identifiant croissant ; l'observation devient la référence.
  Les observations sont faites même quand l'option est désactivée, pour ne
  pas notifier en rafale à son activation.
- R-264 Message : `[Zenith] <texte localisé> : <nom>`, ajouté
  localement au journal (type message système) par `IChatGui.Print`. Rien
  n'est envoyé au serveur.
- I-260 Aucune notification à la première observation ; un ensemble n'est
  notifié à nouveau qu'après être sorti de `Complete`.

## F28. Interface native (KamiToolKit, pilote)

```
ProgressRow ::= ⟨libellé, ratio: [0,1], pourcentage, compte, section?⟩
ItemRow     ::= ⟨id, icône, nom, état: Owned | Missing | Unknown, sources, info-bulle⟩
```
- R-270 Une fenêtre native du jeu (addon KamiToolKit), ouverte et fermée par
  `/zenith native`, existe en parallèle de la fenêtre ImGui, qui reste
  l'interface par défaut et n'est pas modifiée. Pages, choisies dans une barre
  latérale comme en F20 : Récapitulatif, Liste de souhaits, Ensembles de tenues
  (R-283 à R-287), puis chaque section de collectables (F12–F18, F26). Une page est construite à sa première
  ouverture. Elle partage la configuration de la fenêtre ImGui (filtres de
  chaque section, paramètres généraux F24) ; la recherche et le filtre
  d'extension de chaque section lui sont propres et ne sont pas sauvegardés.
  Sa position est mémorisée par KamiToolKit.
- R-271 Ligne de progression d'une section connue : ratio = `owned / total`
  borné à [0, 1] (0 si `total = 0`), pourcentage = `ratio × 100` à une décimale
  suivi de ` %` (culture d'affichage), compte = `Text.Progress(owned, total)`.
  Section inconnue (R-191) : ratio 0, pourcentage `?`, compte `? / total`.
- R-272 Récapitulatif natif : en-tête `Text.GlobalProgress(owned, total,
  pourcentage)` ; une ligne par section dans l'ordre du récapitulatif (F20),
  avec sa section ; une ligne par extension dans l'ordre du récapitulatif,
  toujours connue et sans section.
- R-273 Ligne d'objet : une par résultat de `CollectibleQueryEngine.Apply`
  (F13, même requête que la section ImGui avec la recherche native), dans le
  même ordre ; les objets exclus par les paramètres généraux n'y figurent donc
  pas (R-232). État `Owned` ou `Missing` si la possession est connue, sinon
  `Unknown`. Sources : descriptions jointes par ` · `, ou `Text.UnknownSource`
  s'il n'y en a aucune. Info-bulle : description de l'objet sans espaces aux
  bords, vide si absente.
- R-274 Navigation : un clic sur une ligne de section ouvre la page native de
  cette section si elle existe ; sinon, pour une section connue (`Sections.All`),
  il la sélectionne dans la fenêtre ImGui et ouvre celle-ci ; une section
  inconnue ou vide ne fait rien.
- R-275 Les listes longues utilisent la liste virtualisée de KamiToolKit
  (`ListNode` : un nœud par ligne visible, recyclé au défilement) ; pas de
  pagination.
- R-276 Décompte d'une section native : `Text.CollectibleSummary(owned,
  total)` sur toute la section, objets exclus non comptés (R-123, R-232),
  indépendamment des filtres ; possession inconnue : `Text.CollectibleTotal(total)`
  (comme l'en-tête de la section ImGui).
- R-277 Filtre d'extension (remplace le regroupement par extension de F21 dans
  la fenêtre native) : choix « Toutes les extensions » (par défaut) ou une
  extension. Choix proposés : « Toutes », puis les extensions des objets non
  exclus de la section, dans l'ordre de F21 (croissant, extension inconnue en
  dernier). Le filtre s'applique au résultat de R-273 sans changer l'ordre. Un
  choix qui n'est plus proposé (paramètres généraux modifiés) revient à
  « Toutes ». Propre à la fenêtre native, non sauvegardé, remis à « Toutes »
  par la réinitialisation des filtres.
- R-278 Options avancées : un bouton engrenage ouvre une petite fenêtre native
  avec le tri et son sens (F13), les sources à inclure ou exclure (F23, une
  case « Inclure » et une case « Exclure » par catégorie, exclusives comme
  dans `CategorySelection`) et les paramètres généraux (F24, sans le
  regroupement global, sans objet dans la fenêtre native). Tout est partagé
  avec la fenêtre ImGui et sauvegardé. Ligne de catégorie : `⟨clé, libellé,
  incluse, exclue⟩`, une par catégorie de la section (R-124), dans l'ordre de
  la section. Le bouton de réinitialisation remet à zéro recherche, état,
  sources et extension (comme F13).
- R-279 Colonnes propres à une section, comme dans la fenêtre ImGui : numéro
  (cartes Triple Triad et magies bleues : `order`, suivi de `★` répété
  `rarity` fois s'il est non nul), points (hauts faits : `rarity`), partition
  abîmée (sections dont un objet a une recette, F16 : état de
  `RestorationOrNone`, donc aucun pour un objet obtenu, R-152). Quand l'état de
  restauration n'est pas `None`, son détail (une ligne par recette) suit la
  description dans l'info-bulle, séparé par une ligne vide.
- R-280 Étoile de souhait (F22) par ligne, quand un personnage est connecté :
  `On` si l'objet est dans la liste, sinon `Off`, sauf pour un objet obtenu
  dont la possession est connue, qui n'en a pas (`None`, R-243). Sans
  personnage : `None`. Cocher ou décocher bascule l'objet (R-241).
- R-281 Bandeau d'une section, sous la barre d'outils : « aucun personnage »
  (`Text.NoCharacterCollectibles`) si la possession est inconnue ; le nombre
  d'objets exclus (`Text.ExcludedCount`, R-233) s'il est non nul ; pour les
  hauts faits et les titres, l'avertissement R-252 ou R-293 si la possession
  est connue mais la liste du jeu pas encore chargée. Dans cet ordre ; l'avertissement R-252
  est marqué comme alerte. (Exclus : voir R-970.)
- R-282 Liste de souhaits native (F22) : sans personnage, le message
  `Text.WishlistNoCharacter` (R-240). Sinon, une ligne par objet souhaité de
  chaque section de collectables, sections dans l'ordre de la barre latérale,
  objets dans l'ordre du catalogue de la section, y compris les objets exclus
  (comme R-212), avec le titre de leur section ; aucun filtre. Les ensembles
  de tenues souhaités viennent en premier, dans l'ordre du catalogue, exclus
  compris : icône de l'ensemble, nom, état `Owned` s'il est `Complete`, sinon
  `Missing` (`Unknown` sans personnage), sources. Aucune ligne :
  `Text.WishlistEmpty`.
- R-283 Page native des ensembles de tenues (F8, F11) : barre d'outils avec la
  recherche (noms d'ensembles et de pièces, R-70, R-71), le filtre de sexe
  (F6), le filtre d'extension (R-277, extension de l'ensemble R-202),
  l'engrenage (R-287), la réinitialisation et le décompte
  `Text.CollectibleSummary(terminés, ensembles)` du résumé de la vue (F11 :
  hors `NotApplicable` et exclus), ou `Text.CollectibleTotal(ensembles)` sans
  personnage. Puis, côte à côte, la liste des ensembles et le détail de
  l'ensemble sélectionné.
- R-284 Bandeau des ensembles : `Text.OutfitSummary` avec personnage, sinon
  `Text.NoCharacterOutfits` ; avec personnage, `Text.NotYetRead` si des sources
  de possession ne sont pas encore lues (R-85, alerte) ; le nombre d'exclus
  (R-233) s'il est non nul. Dans cet ordre. (Exclus : voir R-970.)
- R-285 Ligne d'ensemble : une par résultat de `SetQueryEngine.Apply` (même
  requête que la section ImGui, avec la recherche native), filtrée par
  extension sans changer l'ordre. `⟨id, icône, nom, pièces « acquises/total »,
  à ranger (R-36, 0 sans personnage), état d'achèvement, souhait⟩`. Souhait
  comme R-280, un ensemble étant obtenu s'il est `Complete` avec personnage.
- R-286 (panneau remplacé par la fiche, F156) Sélection : un clic sur une ligne sélectionne l'ensemble (propre à la
  fenêtre native, non sauvegardée). Le détail montre l'ensemble sélectionné
  tant qu'il existe dans la vue, même s'il sort de la liste filtrée ; sinon
  `Text.SelectSet`. Détail : icône, nom, `Text.SetDetail(état, acquises,
  total)`, suivi de `Text.ToStoreCount` si des pièces sont à ranger avec
  personnage ; les sources (descriptions jointes par ` · `, ou
  `Text.UnknownSource`) ; puis une ligne par pièce, dans l'ordre de
  l'ensemble : icône, nom, emplacement, état (F3) ; une pièce non comptée
  (`Counting ≠ Counted`, F5, F6) est grisée et suivie de la raison.
- R-287 Options des ensembles (engrenage, comme R-278) : états d'achèvement
  à montrer (une case par état ; aucune case = tous, R-72), tri et sens,
  sources, paramètres des ensembles (bahut exclu F5, notification F27) et
  paramètres généraux (F24).
- I-270 Les lignes d'objet sont en bijection ordonnée avec le résultat de la
  requête (mêmes identifiants, même ordre) et `état = Unknown` si et seulement
  si la possession est inconnue.
- I-271 `0 ≤ ratio ≤ 1` pour toute ligne de progression.
- I-273 Les lignes d'ensemble sont en bijection ordonnée avec le résultat de la
  requête F8 filtré par extension ; les lignes de pièce, avec les pièces de
  l'ensemble.
- I-272 Les choix d'extension autres que « Toutes » partitionnent les lignes
  sans filtre d'extension : chaque ligne apparaît sous exactement un choix,
  dans le même ordre relatif ; « Toutes » ne retire rien.

## F10. Garantie de lecture seule (P-0)

- R-90 Analyse des métadonnées de l'assembly du plugin : toute référence à
  un membre d'un type de `FFXIVClientStructs` hors de la liste blanche est
  une violation.
- R-91 Les accesseurs `set_*` et les membres des types imbriqués
  `MemberFunctionPointers`, `Addresses`, `Delegates` et
  `StaticAddressPointers` ne sont jamais autorisés.
- R-92 Toute référence à `IGameInteropProvider`, `ISigScanner` ou
  `ICommandManager.ProcessCommand` est une violation.
- R-93 La liste blanche se compare sur le nom complet du type, le nom du
  membre et sa signature : une surcharge d'un membre autorisé n'est pas
  autorisée implicitement.
- R-94 Confinement : seul le type `Zenith.Game.GameStateReader`
  peut référencer un membre de `FFXIVClientStructs`.
- R-95 Absence d'écriture : l'IL de `GameStateReader` ne contient aucune
  écriture indirecte (`stind.*`, `stobj`, `initobj`, `cpobj`, `cpblk`,
  `initblk`), aucun `calli`, ni aucun `stfld`/`stsfld`/`ldflda`/`ldsflda`
  sur un champ de `FFXIVClientStructs` (sauf `ldflda` sur un champ marqué
  « adresse » dans la liste blanche, nécessaire pour appeler une méthode
  d'instance d'une structure imbriquée, par exemple `UIState.Cabinet`).
  R-95 couvre ce que R-90 ne voit pas : un `Span<T>` renvoyé par un
  accesseur autorisé (`PrismBoxItemIds`) est accessible en écriture, mais
  y écrire exige un `stind`.

- R-96 Seule exception, à la demande de l'utilisateur (F27) : l'affichage
  local d'un message par `IChatGui.Print(XivChatEntry)`, référencé
  uniquement par `Zenith.Services.CompletionNotifier`. Toute
  autre référence à `IChatGui` est une violation.

- R-97 Deuxième exception, à la demande de l'utilisateur (F28) : le mod n'est
  plus strictement en lecture seule, pour afficher une interface native. Seuls
  les types de l'espace de noms `Zenith.Ui.Native` (types imbriqués
  compris) référencent l'assembly `KamiToolKit`. R-94 s'applique toujours : ce
  code ne référence aucun membre de `FFXIVClientStructs` lui-même. Limite
  assumée : KamiToolKit crée des fenêtres dans la mémoire de l'interface du jeu
  et utilise `IGameInteropProvider` dans son propre assembly, hors de portée de
  cette analyse, qui ne porte que sur l'assembly du plugin.
- R-98 Troisième exception, à la demande de l'utilisateur (F32, menu des
  objets) : la seule classe `Zenith.Ui.Native.ItemMenu` (types
  imbriqués compris) peut référencer, en plus de KamiToolKit, ces membres de
  `FFXIVClientStructs` et aucun autre : le délégué d'événement
  `AtkEventListener.Delegates.ReceiveEvent` (pour reconnaître le clic droit),
  `AgentTryon.TryOn` (essayer un objet), `AgentRecipeNote.Instance` et
  `AgentRecipeNote.SearchRecipeByItemId` (chercher la recette), et depuis
  F33 `ActionManager.Instance` et `ActionManager.UseAction` (équiper un
  accessoire de mode possédé : `ActionType.Ornament`), et depuis F51
  `AgentContentsFinder.Instance` et `OpenRegularDuty` (R-552), et depuis F58
  `AgentItemComp.Instance` et `CompareItem` (R-630, demandé par l'utilisateur le
  2026-12-22 : fenêtre de comparaison), et depuis F105 (demandé par l'utilisateur
  le 2026-12-23) `AgentRecipeProductList.SearchForRecipesUsingItem`,
  `AgentRecipeMaterialList.OpenByRecipeId`, `AgentGatheringNote.OpenGatherableByItemId`,
  `AgentFishGuide.OpenForItemId`, `ItemFinderModule.SearchForItem` et
  `AgentChatLog.LinkItem` (R-1070), `AgentMap.SetFlagMapMarker` et
  `AgentChatLog.InsertTextCommandParam` (R-2330), `ActionManager.GetActionStatus`
  et `Telepo.Teleport` (R-2341, atteint le serveur), avec leur `Instance`. Ces appels ouvrent des
  fenêtres du jeu ou, pour « Équiper », font ce que fait le jeu quand le
  joueur utilise l'accessoire ; ils ne partent que d'un clic du joueur dans le
  menu. Limite : l'analyse ne vérifie pas l'argument `ActionType` ; seul
  `ItemAction.Equip` mène à `UseAction`.

Pourquoi l'analyse ne porte que sur les métadonnées et l'IL : on obtient
ainsi une preuve statique, vérifiée à chaque build, qui ne dépend pas de
l'exécution du jeu.

## F77. Mandats en deux catégories, recette des bardes

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-700.

- R-790 Un mandat a deux catégories-boutons : « Récompenses », ouverte par défaut, et « Livraison », grisée s'il n'y a rien à livrer. Niveau,
  métier, PNJ, lieu et départ restent au-dessus.
- R-791 Un objet à livrer ne dit pas s'il est possédé ou obtenu ; il mène à sa fiche. Une récompense le dit toujours.
- R-792 Une barde dont l'objet a une recette porte en fin de ligne une flèche « Voir la recette », aussi dans son menu : l'onglet Artisanat
  montre la recette et la fenêtre « Détails » s'ouvre dessus.
- R-793 Une quête sans icône dans le jeu (180, sans rubrique du journal) n'en dessine pas dans l'enchaînement.

## F78. Valeurs des cartes, lieux de pêche, positions des monstres

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-692 et R-774.

- R-800 L'image d'une carte de Triple Triade porte, comme dans le jeu, ses étoiles, ses quatre valeurs (haut, droite, bas, gauche ; 10 s'écrit
  « A ») et le symbole de son type. Une carte sans valeurs connues n'en montre pas. La liste ne répète pas les valeurs.
- R-801 Le type (Primordial, Héritier, Homme-bête, Garlemaldais) est aussi écrit sous l'image ; il est un filtre et un regroupement.
- R-802 Fiche d'un poisson : conditions, poissons à prendre avant, méthode, puis lieux de pêche. Seule la liste des lieux défile ; le reste est
  figé. Les lieux prennent au plus la moitié de la place restante quand une catégorie est affichée dessous, toute la place sinon.
- R-803 Toutes les positions de monstres de LuminaSupplemental sont gardées, pas seulement celles des monstres dont le butin est connu.

## F79. Fiches aérées, recettes condensées

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-710 et R-711.

- R-810 Le haut d'une recette (métier, difficulté, solidité, qualité, possédés, réalisables) garde une ligne chacun, resserrée : 18 px au lieu
  de 26.
- R-811 Un petit espace (8 px) précède le titre de chaque section d'une fiche, quête comprise, sauf en haut d'une liste ou juste sous un autre
  titre.
- R-812 Une liste de fiche ne montre que des lignes entières ; sa dernière ligne reste toujours atteignable.
- R-813 Un montant d'expérience (quête, mandat, livraison à la Grande Compagnie) n'écrit pas le mot : l'icône du jeu le précède, comme pour les
  gils (R-703).

## F80. Deux colonnes, matérias et teintures actuelles, pochettes de cartes

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-723, R-740, R-753, R-790 et R-810.

- R-820 Une ligne de fiche peut avoir une seconde colonne, avec son libellé et sa valeur : la qualité d'une recette en face de sa solidité, les gils
  d'un mandat en face de son expérience. Sans la première, la seconde a sa propre ligne.
- R-821 Les matérias disparues du jeu ne sont dans aucun onglet : toute lignée (feuille `Materia`) dont un rang est retiré du jeu ou n'est plus
  échangeable. Les autres ont aussi pour provenance la « Matérialisation ».
- R-822 Les teintures disparues (groupe 60 du jeu, « délaissées au profit de nouveaux produits ») et les sept anciens pigments ne sont dans aucun onglet.
- R-823 La fiche d'une teinture n'a que « Sources » et « Recyclage » : ni utilisations, ni éthérolyse (aucune teinture n'en a).
- R-824 Un échange mène à la fiche de l'objet demandé, quand on sait où le trouver.
- R-825 Les chiffres d'une pièce d'aéronef ou de sous-marin sont des lignes resserrées (R-810).
- R-826 Un objet qui ne contient que des cartes de Triple Triade dit, dans la liste et en tête de fiche, combien sont obtenues sur le total ; rien
  sans personnage.

## F81. Marchands nommés, fiches resserrées

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-708, R-711, R-774, R-776, R-810 et R-825.

- R-830 Un prix dit toujours chez qui : le marchand et sa zone, son nom seul quand le jeu ne dit pas où il est, l'officier de la logistique et l'icône des
  sceaux pour une Grande Compagnie. Une vente chez un marchand sans lieu cède la place à celle chez un marchand situé. Un vendeur inconnu
  n'est affiché, comme « marchand inconnu », que faute d'autre provenance (vente) ou d'autre échange.
- R-831 Seconde colonne (R-820) : le nombre réalisable en face du nombre possédé, les gils d'une quête en face de son expérience, les sceaux d'une
  livraison en face de l'expérience, un chiffre sur deux d'une pièce d'aéronef ou de sous-marin.
- R-832 Lignes resserrées : conditions d'une recette ; niveau, PNJ et lieux d'un mandat ; conditions, départ et nature d'une quête ; lieux de pêche.
- R-833 La méthode de pêche n'a plus de titre : elle vient en premier, sous le nom du poisson.
- R-834 Les sceaux ont l'icône de la Grande Compagnie du personnage, leur nom sans personnage ou sans compagnie.

## F82. Pièces de tenue, livraisons en tableau, marchands situés

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-697, R-776, R-777, R-831 (sceaux) et R-834.

- R-840 Un clic sur une pièce d'une tenue ouvre son onglet et sa fiche ; l'étoile garde son rôle.
- R-841 Un marchand absent des fichiers habituels est cherché dans les autres zones habitées (Gold Saucer, quartiers résidentiels, lieux d'aventure,
  exploration cosmique…) et dans les fichiers de second rang. Un lieu habituel passe avant ceux-là.
- R-842 Le niveau et le lieu d'un ALÉA sont des lignes resserrées.
- R-843 Une livraison de compagnie est un tableau, une ligne par niveau : icône du métier (son nom au survol) et niveau, quantité, expérience,
  sceaux. Une valeur absente laisse sa case vide.
- R-844 Aucun onglet n'est groupé à l'ouverture ; les matérias et les teintures peuvent toujours l'être par provenance.

## F83. Tableaux avec en-têtes, statistiques d'équipement, fiche de monstre

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-731, R-740, R-763, R-775, R-812, R-830, R-834 et R-843.

- R-850 Un titre de section n'est jamais la dernière ligne visible d'une liste quand son contenu est plus bas : il attend, avec lui, le défilement.
  Les conditions et la méthode d'un poisson sont des lignes resserrées, pour laisser plus de place aux catégories.
- R-851 Les provenances, utilisations et résultats de recyclage qui ont plusieurs informations sont des tableaux ; chaque colonne a un en-tête, dans
  le titre de la section. Une colonne vide partout n'est pas affichée. Quand un texte ne tient pas, les colonnes
  se partagent la largeur selon leur contenu ; un texte encore trop long est entier au survol.
- R-852 Une livraison de compagnie a pour en-têtes « Niveau », « À livrer », « Expérience » et « Sceaux ».
- R-853 Le point médian ne sépare plus rien : virgule, point-virgule, deux-points ou parenthèses dans les textes d'une seule case.
- R-854 La fiche d'une arme, d'une armure, d'un accessoire ou d'un outil commence par ses chiffres, en lignes resserrées sur deux colonnes : niveau, niveau
  d'objet, dégâts, délai, défenses, blocage, attributs, emplacements de matéria. La valeur en haute qualité suit la valeur normale.
- R-855 La fiche d'un monstre n'a plus de catégories : lieux (avec région), instances, butin et carnet de chasse (page et nombre à vaincre) se suivent.

## F84. Lieux de pêche bornés, cases tronquées, métier et niveau d'une recette

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-802, R-810, R-843, R-850, R-851 et R-852.

- R-860 Les conditions et la méthode d'un poisson reprennent la hauteur normale. Quand une catégorie est affichée dessous, la liste des lieux montre au
  plus cinq lieux et défile ; tout le reste de la hauteur va à la catégorie, qui défile aussi.
- R-861 La quantité d'une livraison de compagnie est un nombre seul, sous l'en-tête « Quantité ».
- R-862 Un échange n'a pas de colonne pour le lieu : il est dit au survol, et la loupe y mène.
- R-863 Une case reçoit sa taille avant son texte : un texte trop long est coupé par « … », jamais écrit sur la case voisine.
- R-864 Le métier d'une recette et son niveau (avec ses étoiles) sont dans deux colonnes ; seul le niveau est coloré selon le personnage.

## F85. Fiches : défilement réel, colonnes mesurées, quantités à droite

Demandes de l'utilisateur le 2026-12-22. Ces règles l'emportent sur R-851 (largeur des colonnes) et R-863.

- R-865 Une page plus haute que sa liste défile et montre son ascenseur : la hauteur du contenu est celle de toutes ses lignes, et non celle de la liste.
- R-866 Les colonnes d'un tableau sont placées d'après la largeur mesurée des textes. Un texte plus long que sa place est coupé par « … » par le plugin,
  et entier au survol. Deux cases ne se recouvrent jamais.
- R-867 Une colonne « Quantité » est alignée à droite, en-tête compris.

## F86. Lignes sans double affichage, mandats sur deux colonnes, marge des listes sans suivi

Demandes de l'utilisateur le 2026-12-22.

- R-870 Une ligne de tableau ne montre que ses cases : l'étiquette, l'icône, la quantité et la valeur d'une ligne ordinaire y sont vides et hors de vue.
  Une ligne est visible avant de recevoir son contenu : le jeu peut dire déjà caché ce qui ne l'est pas, et le masquage est alors ignoré.
- R-871 Les cases sont mesurées avant que la fiche soit partagée entre partie fixe et partie défilante : les lieux de pêche suivent leurs en-têtes.
  Des lignes de tableau sans titre sont aussi placées.
- R-872 Le niveau et la classe d'un mandat sont dans deux colonnes.
- R-873 Un onglet sans suivi n'a pas de marge pour l'étoile de la liste de souhaits.

## F87. Pièces des GM, provenances en tableau, livre d'une recette, filtres par propriété

Demandes de l'utilisateur le 2026-12-22.

- R-880 Les armes, outils et armures que le jeu décrit comme réservés aux GM (« Fits: Game Masters » en anglais) ne sont dans aucun onglet. Remplacée par R-1110 : ils sont listés, et exclus par un filtre actif par défaut.
- R-881 Une provenance par artisanat (métier avec son icône) ou par quête est un tableau comme celui des mandats : le nom avec son icône, puis le niveau.
- R-882 Le livre d'une recette ou d'un poisson et l'équipement requis ont l'icône, l'infobulle et le menu de leur objet ; un clic ouvre sa fiche.
- R-883 Une colonne « Quantité » a un peu plus de place que son texte le plus long, et le jeu ne coupe plus les cases : le plugin l'a déjà fait.
- R-884 Les lignes qui sont des objets, ou qu'un objet débloque, se filtrent par propriété : oui, non ou indifférent. Une propriété que tous les
  objets d'un onglet ont, ou qu'aucun n'a, n'est pas proposée. Une ligne sans objet ne répond ni oui ni non. Rareté, emplacements de matéria,
  tranche de niveau d'objet, taille et eau d'aquarium sont des listes de choix. Les filtres se cumulent.
- R-885 (Colonne remplacée par R-890.) Les propriétés ont leur colonne, à droite dans la fenêtre des filtres ; « Réinitialiser » les efface aussi.

## F88. Fenêtre des filtres en trois catégories

Demande de l'utilisateur le 2026-12-22 : la colonne des propriétés (R-885) prenait trop de place.

- R-890 La fenêtre des filtres d'un onglet a des catégories en haut : Filtres, Propriétés, Sources, dans cet ordre. Une catégorie sans contenu
  n'est pas proposée ; « Filtres » (avec le tri et les réglages) l'est toujours. Les fenêtres sans tri ni sources (R-442) n'en ont pas.
  Remplace la colonne de R-885.
- R-891 La première catégorie est ouverte ; ensuite la dernière choisie, tant qu'elle existe.
- R-892 La fenêtre a la hauteur de la fenêtre principale (revue le 2026-12-23), ou plus si une catégorie ne défile pas et en demande plus, et n'en change pas ; « Réinitialiser » est en bas, visible partout, et efface les trois.

## F89. En-têtes de colonnes et vraies colonnes dans les listes des onglets

Demande de l'utilisateur le 2026-12-22 : des en-têtes dans toutes les listes ; ce qu'un tiret cadratin séparait va dans de vraies colonnes.

- R-900 Une ligne de liste donne ses informations en cases, une par colonne de son onglet, prises à la source (jamais en redécoupant un texte).
  Par onglet : provenance et détail par défaut ; type, niveau, lieu, métier, horaire, niveau d'objet, livre, journal… quand l'onglet les a.
  Aucune case ne contient de tiret cadratin mis par le plugin.
- R-901 Plusieurs provenances : catégories distinctes séparées par « , », détails par « ; ». Une valeur absente laisse la case vide.
- R-902 Les colonnes sont placées par une seule fonction, pour les lignes et pour les en-têtes : dans l'ordre, sans chevauchement, dans la place
  donnée ; les colonnes de texte se partagent la place restante, toutes rétrécissent s'il en manque.
- R-903 Chaque liste d'onglet a ses en-têtes, fixes au-dessus : récapitulatif, liste de souhaits, recommandations, tenues et leurs pièces, étapes
  d'une relique. Les en-têtes disparaissent avec leur liste. Une colonne que le regroupement répète est retirée (R-648).
- R-904 Une tenue et une pièce sont sur une ligne haute à colonnes, leurs textes sur deux lignes au besoin (remplace R-359). L'état d'une pièce
  est une colonne ; plus de colonne « Précision » (revu le 2026-12-23).
- R-905 La fenêtre principale fait 1120 de large (1000 avant).

## F90. Choix des colonnes

Demande de l'utilisateur le 2026-12-22 : choisir les colonnes affichées ; puis, le même jour, dans une fenêtre à part des filtres.

- R-910 Un engrenage dans la barre de l'onglet, après les filtres et leur réinitialisation, ouvre la fenêtre « Paramètres » de l'onglet : une case
  par colonne. Le nom est toujours affiché. La fenêtre des filtres ne parle pas des colonnes. Une seule des deux est ouverte à la fois (R-551).
- R-911 En plus de ses colonnes, un onglet propose, cachés d'office : extension, version (là où elle est connue précisément), niveau d'objet, prix de
  vente aux marchands, et une colonne par critère de filtre (oui ou non pour les propriétés). Ni doublon d'une colonne existante, ni colonne
  vide sur tout l'onglet. Les tranches de niveau et les butins n'en ont pas.
- R-912 Le choix est sauvegardé par onglet ; seul ce qui diffère du réglage d'office l'est. « Colonnes par défaut » y revient. « Réinitialiser les
  filtres » n'y touche pas.
- R-913 Les paramètres d'un onglet sont rangés par catégories, comme les filtres (R-890) ; « Général » (R-924) est la première, puis « Colonnes ».
- R-914 Seules les colonnes affichées sont calculées. Changer de colonnes garde la position dans la liste.
- R-915 Une colonne à deux réponses (les propriétés, et « Tenue » pour les armures) montre la coche verte ou la croix rouge du jeu, centrée sous son
  titre, à la place de « Oui » et « Non ». Sans réponse (pas d'objet), rien n'est dessiné.
- R-916 Le jaune dit un état intermédiaire (en cours, débloqué, à ranger), un avertissement, ou l'étoile de souhait ; rien d'autre. Exception choisie par l'utilisateur : la couleur
  des filtres (R-963). Emplacement, métier et type sont gris comme les autres colonnes d'information ; l'onglet et la quête en cours sont blancs, la surbrillance les désigne.

## F91. Suivi désactivable

Demande de l'utilisateur le 2026-12-22 : pouvoir désactiver tous les mécanismes de suivi d'un coup, ou onglet par onglet.

- R-920 Un onglet est suivi si le suivi général est actif, si l'onglet a quelque chose à suivre (R-724) et s'il n'a pas été exclu. Tout est suivi
  d'office. Les pièces de tenue souhaitées suivent Tenues ou Armures : l'un des deux suffit. Un nom inconnu n'empêche rien.
- R-921 Un onglet non suivi se lit comme un onglet d'information : ni état, ni barre, ni compte de ce qui est obtenu, ni filtre ou
  regroupement par état, ni avancement de donjon. Il montre toutes ses lignes, même avec un filtre d'état enregistré.
  (revue le 2026-12-23) L'étoile de souhait reste, sauf dans un onglet d'information ; la colonne « Pièces » des tenues aussi, avec leur seul nombre.
  La colonne « Étapes » des reliques aussi : un rond vide par étape, qui ne dit pas ce qui est obtenu ; elle trie alors par nombre d'étapes.
- R-922 Il ne compte pas dans le récapitulatif, les recommandations, les notifications ni les états des fiches. Les souhaits
  et les réglages sont gardés. Au retour du suivi, ce qui a été obtenu entre-temps n'est pas annoncé en rafale.
- R-923 Suivi général coupé : récapitulatif et recommandations quittent la barre latérale, la liste de souhaits reste (revue le 2026-12-23) ; la page d'ouverture est alors le
  premier onglet si celle choisie a disparu.
- R-924 Réglages : une page « Suivi » dans les paramètres (l'interrupteur général, puis une case par onglet) ; une catégorie « Général », la première,
  dans les paramètres de chaque onglet suivi, Tenues compris (« Suivi » avant le 2026-12-23).

## F92. Anti-spoil

Demande de l'utilisateur le 2026-12-22 : ne pas révéler ce que le personnage n'a pas encore atteint. Tout est activé d'office (R-937).

- R-930 Règles, chacune avec sa case : extensions pas encore atteintes ; quêtes ni faites ni disponibles ; instances pas encore déverrouillées ;
  équipement d'un niveau supérieur au plus haut niveau du personnage ; lieux dont aucune éthérite n'est activée.
- R-931 L'extension atteinte est la plus récente dont une quête de l'épopée est faite ou disponible (la première à défaut).
- R-932 Ce qui est obtenu ou fait n'est jamais masqué. Ce qu'on ne sait pas situer (extension ou niveau inconnus, zone sans éthérite) non plus.
  Sans personnage, rien n'est masqué. Les souhaits et les objets possédés (recommandations) non plus.
- R-933 Une ligne masquée montre « ??? » sans icône, infobulle, clic, menu ni bouton ; son état reste. Un groupe entièrement masqué perd son titre.
  Une recherche ne trouve pas les lignes masquées. Option : retirer ces lignes au lieu de les montrer.
- R-934 S'applique aux onglets, aux tenues, aux étapes des reliques, aux fiches (butins, sources, utilisations, récompenses) et à
  l'enchaînement des quêtes, dont l'infobulle ne nomme plus les autres quêtes.
- R-935 Un lieu masqué devient « ??? » et perd son bouton de carte ; le reste de la ligne reste lisible.
- R-936 L'extension d'un objet vient de LuminaSupplemental, réduite à des plages d'objets par extension, embarquées.
- R-937 (2026-12-23) Toutes les options sont activées d'office, le retrait des lignes compris. Une configuration d'avant (version 1) où aucune
  n'était activée prend ces valeurs une fois ; si le joueur en avait activé une, ses choix sont gardés.
- R-938 (2026-12-23) Les options sont une section « Anti-spoil » de la page Général des paramètres ; chaque règle dit elle-même « Ne pas révéler… ».

## F93. Progression de l'épopée

Demande de l'utilisateur le 2026-12-22 : une barre globale avec des points d'étape par extension et patch, le nombre de quêtes avant le prochain, et un peu de jeu.

- R-940 Une étape par patch principal (4.56 compte avec 4.5) des quêtes de l'épopée, dans l'ordre ; versions d'une même quête et quêtes devenues impossibles ne comptent pas.
- R-941 L'étape atteinte est la dernière dont une quête est faite ou disponible ; celles d'avant sont franchies même si le jeu y connaît des quêtes ajoutées depuis.
  L'étape en cours est l'étape atteinte, ou la suivante si elle est finie. Tout est fini quand il n'en reste pas.
- R-942 (revue le 2026-12-23) La page montre le rang et le total, puis sur une ligne une barre par extension, de même largeur, son nom dessous
  (vert une fois finie, blanc en cours, gris ensuite), puis toutes les étapes par extension. Ni repères verticaux, ni section « Prochain palier ».
- R-943 Un rang par extension terminée, un dernier quand tout est fini ; une étoile par étape franchie.
- R-944 La page est absente quand les quêtes ne sont pas suivies, ou si le joueur l'a retirée. L'anti-spoil masque les extensions pas encore atteintes et leurs étapes.
- R-945 Le patch d'une quête vient de xivapi/ffxiv-datamining-patches (depuis 4.4) et de la liste des quêtes de consolegameswiki (avant), réduits à des plages embarquées.
  Une quête inconnue compte avec le dernier patch connu de son extension.
- R-946 (2026-12-23) Paramètres > Débogage : simuler l'avancement de l'épopée (non enregistré), au choix aucun, l'arrivée à un patch ou l'histoire
  terminée. Tout ce qui précède est fait, la première quête du patch est disponible, le niveau est le plus
  haut que les quêtes de ce patch demandent : arrivé à une extension, son équipement est visible (revu le 2026-12-23).
- R-947 La simulation ne change que la page « Épopée » et l'anti-spoil. Pour celui-ci, les quêtes de l'épopée et les instances qu'elles ouvrent suivent
  la simulation ; ce qui est d'une extension ou d'un niveau au-delà compte comme non obtenu, verrouillé et non visité ; le reste garde son état réel.
  États affichés, totaux, cache, souhaits et notifications ne changent jamais. Sans personnage, elle n'a pas d'effet.

## F94. Tri par colonne

Demande de l'utilisateur le 2026-12-23 : trier les listes sur toutes les colonnes de F90.

- R-950 Le tri d'un onglet propose, après l'ordre du jeu, le nom et l'identifiant, chacune de ses colonnes, affichée ou non. Les colonnes d'état et de
  progression ne sont proposées que si l'onglet est suivi. La vue des reliques garde les trois premiers.
- R-951 Un nombre, un patch ou un niveau se trie par valeur ; une extension par son rang ; un critère de filtre dans l'ordre de ses choix ; oui avant
  non ; l'état : obtenu, disponible, manquant ; le reste par ordre alphabétique, sans casse ni accents.
- R-952 Une ligne sans valeur est toujours à la fin, quel que soit le sens. À valeur égale, l'ordre du jeu départage.
- R-953 Le choix est sauvegardé par onglet. Une colonne qui n'est plus proposée rend le tri choisi avant elle. Un regroupement garde ses groupes, triés à l'intérieur.

## F95. Part des filtres dans la barre d'un onglet

Demande de l'utilisateur le 2026-12-23 : voir sur la barre, d'une autre couleur, la progression de ce qui est filtré, et le nombre d'objets filtrés à gauche du total.

- R-960 Dès qu'un filtre (recherche comprise) est actif dans un onglet suivi, Tenues compris, la barre montre la part des lignes listées, à l'échelle du
  total : un segment à cheval sur la limite de la progression, l'obtenu à gauche en couleur vive, le manquant à droite en plus sombre.
  La progression globale ne bouge pas. Le tri et le regroupement ne sont pas des filtres.
- R-961 (revue le 2026-12-23) L'avancement de ce qui est filtré, « Filtre : obtenus / filtrés », est au pied de la liste (R-970), de la couleur du
  segment, et dans l'infobulle de la barre. Plus de nombre à gauche du total. Dans les reliques, ce sont leurs étapes, comme le total.
- R-962 Le segment ne compte que ce que compte le total : ni exclus, ni non suivis. Il ne sort pas de la barre ; une part non nulle garde au moins deux
  pixels quand la place existe. Sans personnage, rien n'est obtenu.
- R-963 La couleur se règle dans Apparence, avec les autres couleurs de barre ; l'aperçu la montre. Défaut : #FFDB38FF (choix de l'utilisateur, 2026-12-23).

## F96. Pied des listes

Demande de l'utilisateur le 2026-12-23 : sortir de l'en-tête « Sélection : x / y » et « x exclus par les paramètres généraux ».

- R-970 Sous la liste d'un onglet, suivi ou non (revue le 2026-12-23 ; sans suivi, « Filtre : filtrés »), une ligne donne à gauche l'avancement du filtre (R-961, remplace R-476) tant qu'un filtre est actif, à droite le nombre d'exclus (R-233, seulement
  s'il est positif). L'en-tête ne les montre plus ; il garde l'absence de personnage.
- R-971 Tenues : le pied prend toute la largeur de la page, sous la liste et le détail (revue le 2026-12-23).
- R-972 La place du pied est toujours réservée, même vide : la liste ne change pas de taille quand un filtre change.
- R-973 Le bouton « Réinitialiser les filtres », à droite du bouton de configuration, est désactivé tant qu'aucun filtre ni recherche n'est actif.

## F97. Statistiques en colonnes

Demande de l'utilisateur le 2026-12-23 : des colonnes, et leurs tris, pour les statistiques des armes, outils, armures et pièces d'aéronef ou de sous-marin.

- R-980 Équipement : dégâts, délai, blocage, défenses, puis les autres dans l'ordre du jeu, sous leurs noms du jeu. La valeur est celle de la meilleure
  qualité que l'objet peut avoir. Pièces d'aéronef et de sous-marin : rang, les cinq valeurs (avec leur signe), capacité, réparation.
- R-981 Une colonne par statistique qu'au moins une ligne possède, cachée d'office (R-911). Dans les paramètres de l'onglet, elles suivent les autres
  colonnes, sous un titre « Statistiques » ; la liste défile, une case par ligne, dans une fenêtre plus étroite que les filtres (revu le 2026-12-23).
- R-982 Chacune peut trier (R-950), affichée ou non, par valeur, négatifs compris ; sans valeur à la fin (R-952). Pas dans la vue des reliques.

## F98. Source d'une tenue

Demandes de l'utilisateur le 2026-12-23 : des sources lisibles et cliquables ; puis une seule fois pour la tenue, pas à chaque pièce.

- R-990 (revue le 2026-12-23 ; dans la fiche depuis F156) Entre le nom de la tenue et la liste de ses pièces, les sources sont présentées comme les récompenses au choix d'une quête
  (R-623), sous le bouton « Sources » (R-1032) : une ligne chacune, avec la nature, l'icône et le nom. Le nom est celui de la quête, de l'instance, du vendeur… et, pour l'artisanat, de la
  pièce, avec son icône et son infobulle. Au-delà de douze lignes, « n autres ».
- R-991 D'abord la nature qui donne le plus de pièces, puis ce qui mène quelque part, puis l'ordre de R-691. Désynthèse, réduction et extraction ne servent
  que sans rien d'autre.
- R-992 (revue le 2026-12-23) Un clic sur une ligne mène à ce qu'elle nomme : la quête et son enchaînement, le vendeur (F102), sinon la fiche. Un bouton au bout de la ligne
  ouvre la carte quand le lieu est connu. Sans rien où mener, pas de clic.
- R-994 (2026-12-23) Un vendeur est suivi du prix de la tenue : la somme de ce qu'il demande pour chaque pièce, avec l'icône de la monnaie (« Comptable des
  assignats — 475x … »). Pas de prix au-delà de deux monnaies. Un prix sans vendeur connu est présenté de même, sans nom.
- R-995 (2026-12-23) Une source connue de la tenue qui répète les autres lignes n'est pas montrée : « Fabriqué par un artisan » quand une recette est
  donnée, un prix égal à celui d'un vendeur. Une désynthèse qui nomme des objets est remplacée par une ligne pour chacun, qui mène à sa fiche.
- R-993 Sans moyen connu pour les pièces, les sources connues de la tenue ; sans rien, « Provenance inconnue ». L'anti-spoil s'applique (R-934, R-935).

## F99. Horaire du carnet d'exploration

Demande de l'utilisateur le 2026-12-23 : voir en vert les horaires en cours.

- R-1000 Dans la colonne « Horaire », la plage est verte tant que l'heure d'Éorzéa y est, dernière minute comprise ; une plage peut passer minuit. Suivi ou non.
- R-1001 L'heure d'Éorzéa vient de l'heure de l'ordinateur (une journée dure 70 minutes) ; rien n'est lu dans le jeu. La couleur suit l'heure sans changer la liste.

## F100. En-têtes de colonnes

Demande de l'utilisateur le 2026-12-23 : des en-têtes sans infobulle, mieux distingués du tableau, et cliquables pour trier.

- R-1010 (revue le 2026-12-23) La ligne des en-têtes a pour fond l'encart foncé du jeu, dans toutes les listes : il suit le
  thème choisi dans le jeu. Chaque en-tête a une infobulle : son titre entier.
- R-1011 Dans les onglets et la liste des tenues, un clic sur un en-tête trie : croissant, puis décroissant, puis sans tri (l'ordre du jeu). Une autre
  colonne repart de croissant. C'est le même tri que celui de la fenêtre des filtres (R-950), sauvegardé de même.
- R-1012 La colonne qui trie est en blanc, avec ▲ (croissant) ou ▼ (décroissant) devant son nom, jamais coupé. L'ordre du jeu est celui de la colonne « N° ».
- R-1013 Tenues : « Pièces » trie par progression, « État » par état : complètes, en cours, non commencées, ou l'inverse ; sans pièce comptée à la fin.
- R-1014 (revue le 2026-12-23) Toutes les colonnes de toutes les listes trient ; pour les listes sans tri à elles, voir F101. Tenues sans suivi :
  « Pièces » trie par le nombre de pièces, l'état ne trie pas. Un tri enregistré sur la progression vaut alors pour le nombre de pièces, et l'inverse ;
  un tri par état, pour l'ordre du jeu.

## F101. Tri de toutes les listes

Demande de l'utilisateur le 2026-12-23 : le tri par clic (F100) partout.

- R-1020 Reliques, étapes, pièces d'une tenue, souhaits, recommandations, récapitulatif et épopée se trient par chacune de leurs colonnes, avec le cycle
  de R-1011. Sans tri, leur ordre habituel. Les lignes restent sous leur titre (R-1024). Ces tris ne sont pas enregistrés.
- R-1021 Un nombre dans un texte compte comme un nombre (« 9/10 » avant « 10/10 »). Les états vont d'obtenu à manquant, les étapes d'une relique selon la
  part obtenue, les emplacements dans l'ordre du jeu.
- R-1022 Sans valeur, ou masqué par l'anti-spoil : à la fin dans les deux sens. À égalité, l'ordre habituel.
- R-1023 Épopée : les étapes se trient dans leur extension, et les extensions entre elles. Les noms d'extensions et d'étapes suivent l'ordre du jeu.
- R-1024 (2026-12-23) Un tri déplace aussi les sections, dans toutes les listes regroupées : celle qui a la première ligne du tri vient en premier. Une section
  dont aucune ligne n'a de valeur vient à la fin. Sans tri, ou dans l'ordre croissant du jeu, les sections gardent leur ordre ;
  de même pour les tenues par nom croissant, leur ordre habituel.

## F102. Marchands et liens exacts

Demandes de l'utilisateur le 2026-12-23 : aller au PNJ plutôt qu'à sa monnaie ; deux catégories dans le détail d'une tenue ; un lien qui montre l'élément exact.

- R-1030 Un vendeur nommé par les fichiers du jeu a une fiche dans la fenêtre « Détails » : son nom, son lieu (et la carte), puis deux catégories-boutons,
  « Articles » et « Monnaies ». Articles : ce qu'il vend, boutique par boutique, avec le prix et l'état ; un clic mène à la fiche de l'objet. Le même article au
  même prix n'est écrit qu'une fois. Monnaies : les objets qu'il demande, le plus demandé d'abord ; un clic mène à leur fiche. Une catégorie vide est grisée. « Monnaies » est retirée le 2026-12-23 à la demande de l'utilisateur : la colonne « Prix » le dit déjà.
- R-1031 Partout où une provenance nomme un vendeur, un clic mène à cette fiche et non à la monnaie. Vendeur inconnu : la monnaie. L'anti-spoil d'un lieu
  (R-935) vaut pour la fiche de qui s'y trouve.
- R-1032 (dans la fiche depuis F156) Le détail d'une tenue a deux catégories-boutons, « Pièces » et « Sources », chacune sur toute la hauteur. Le choix reste d'une tenue à l'autre et
  n'est pas enregistré.
- R-1040 Un lien vers un élément ne montre que lui, par son identifiant ; sans identifiant connu, ceux qui ont exactement son nom. « Bahamut I » ne montre
  pas « Bahamut II ». Dès que le texte de la recherche change, ou que les filtres sont réinitialisés, la recherche redevient ordinaire.

## F103. Rouleaux abîmés et rangement de l'équipement

Demandes de l'utilisateur le 2026-12-23.

- R-1050 Un rouleau d'orchestrion abîmé a l'état du rouleau qu'il permet de fabriquer, partout où l'état d'un objet est montré (butins, coffres, récompenses) :
  « Obtenu » si ce rouleau est possédé, « Manquant » sinon ; il compte de même dans les décomptes. S'il sert à plusieurs rouleaux, il est obtenu quand
  tous le sont, et mène au premier qui manque.
- R-1051 Armes, outils et armures : « Bahut » et « Coiffeuse » disent si l'objet peut être rangé dans le bahut personnel et dans la coiffeuse mirage. Deux
  colonnes (affichées d'office, avec la coche ou la croix de R-915, et triables), deux filtres (dans « Propriétés », même si tous les objets de l'onglet
  ont la même réponse) et une ligne en fin de chiffres dans la fiche (R-854), même pour une pièce sans chiffres. La coiffeuse prend ce que le jeu permet
  d'utiliser en mirage.

## F104. Donjons au trésor

Demande de l'utilisateur le 2026-12-23.

- R-1060 Les dix donjons où mène une carte au trésor (`ContentType` 9) sont dans l'onglet des donjons, sous la source « Chasse aux trésors », avec leur butin.
- R-1061 Le jeu ne dit pas s'ils ont été terminés : comme les donjons sans fond (R-571), ils n'ont pas d'état « Fait » et ne comptent pas dans l'avancement. Rien ne
  les débloque et ils ne s'ouvrent pas dans l'outil de mission.
- R-1062 Leur niveau est leur niveau de synchronisation, et leur extension celle de ce niveau : celle de la feuille est fausse pour les premiers.

## F105. Menu des objets, suite

Demande de l'utilisateur le 2026-12-23.

- R-1070 Le menu d'un objet a les entrées du jeu, avec ses mots : « Recettes associées » (un ingrédient), « Liste des matériaux de base » (un objet fabriqué),
  « Chercher le mode de récolte » (récolte, pêche ou pêche au harpon), « Nombre possédé » et « Lien d'objet » (tout objet du jeu). Elles ouvrent les fenêtres du jeu (R-98) ;
  « Lien d'objet » écrit le lien dans la ligne de saisie du joueur, sans rien envoyer.
- R-1071 Une entrée qui ne mènerait à rien n'est pas proposée.
- R-1072 Supprimée le 2026-12-23 : le « Diagramme de la synthèse » est une fenêtre du jeu qu'aucune fonction connue n'ouvre ; rien n'est proposé à sa place.

## F106. Folioles irréelles et étapes de reliques

Demandes de l'utilisateur le 2026-12-23.

- R-1080 Les boutiques qu'aucune feuille du jeu ne rattache à un PNJ prennent celui que donne LuminaSupplemental (`ENpcShop`) : le Président pour les folioles irréelles.
- R-1081 Une pièce vendue dans un coffre d'échange a aussi pour provenance cet échange. Un coffre qui contient plusieurs pièces d'une tenue n'est compté qu'une fois dans son prix.
  Les coffres vendus contre des gils ou des sceaux n'en font pas partie.
- R-1082 Dans la fenêtre des étapes d'une relique, un clic sur une étape montre la fiche de l'objet de cette étape.

## F107. Liste de souhaits comme les autres onglets

Demande de l'utilisateur le 2026-12-23. Ces règles l'emportent sur R-306.

- R-1090 La liste de souhaits a une recherche, une fenêtre de filtres, une fenêtre de paramètres (colonnes), un bouton de réinitialisation et un pied de liste.
  Colonnes affichées d'office : onglet, source, détail. Au choix : tenue, extension, version, niveau d'objet, prix de vente et propriétés de l'objet.
  Une colonne au choix qui serait vide pour tous les souhaits n'est pas proposée. Pas de colonne d'état ni d'avancement.
- R-1091 Le regroupement se fait par n'importe laquelle de ces colonnes, affichée ou non ; aucun par défaut. Un souhait qui a plusieurs valeurs est sous chacune ; sans valeur, il est
  sous « Autres », à la fin. Un tri déplace aussi les sections (R-1024).
- R-1092 Filtres : onglet, source, extension, et la recherche, qui lit le nom, la tenue et les sources. Le pied dit combien de souhaits sont montrés.
- I-1090 Sans filtre, chaque souhait est montré au moins une fois, sous chaque regroupement et chaque tri.

## F108. Onglet « PNJ »

Demande de l'utilisateur le 2026-12-23.

- R-1100 Onglet d'information, après les monstres : les noms de `ENpcResident`. Une ligne par personne (R-1130), avec tous ses lieux.
- R-1101 Sources : marchand, donne des quêtes, Triple Triade, mandats, commandes spéciales, transport ; sinon « Autres » pour qui a un lieu, et « Nom seul », exclu par défaut.
  Colonnes : catégorie, fonction, lieu. Filtres : source, extension, région.
- R-1102 La fiche d'un PNJ (R-1030) a au-dessus des boutons sa fonction, son peuple, ses rôles et son lieu, puis trois catégories-boutons : « Articles », « Quêtes » (par
  niveau) et « Triple Triade » (les cartes à gagner). Une catégorie vide est grisée.
- I-1100 Chaque numéro nommé est dans une ligne et une seule.

## F109. Filtres globaux

Demande de l'utilisateur le 2026-12-23. Ces règles l'emportent sur R-314, R-336 et R-880.

- R-1110 Cinq filtres globaux, dans Paramètres > Général : contenu « Legacy » (actif), boutique en ligne (inactif), événements saisonniers (inactif), genre opposé
  (actif), objets réservés aux GM (actif). Les réglages enregistrés avant la version 3 prennent ces valeurs.
- R-1111 Un élément filtré n'est ni listé, ni compté, ni proposé dans les sources (R-232). « Legacy », boutique et événements : toutes ses provenances sont dans les catégories
  filtrées (R-231). Un équipement a pour provenances celles de sa tenue ; sans tenue, il vient de la boutique si c'est sa seule origine.
- R-1112 Genre opposé : tout objet que l'autre genre est seul à pouvoir porter, et une tenue dont toutes les pièces le sont. Sans personnage, rien n'est filtré.
- R-1113 GM : les objets que le jeu décrit comme réservés aux GM (« Fits: Game Masters » en anglais).
- R-1114 Au survol du pied de liste, l'infobulle donne chaque filtre global qui a écarté des éléments, et combien. Un élément écarté par deux filtres est compté sous chacun.

## F110. Règles globales du suivi

Demande de l'utilisateur le 2026-12-23.

- R-1120 Huit règles, dans Paramètres > Suivi : ne pas suivre les objets blancs, roses, verts, bleus, violets (inactives), les éléments d'une classe non débloquée (active), d'une
  extension non débutée (active), d'une extension non terminée (inactive).
- R-1121 Un élément non suivi reste dans la liste, avec l'état « Non suivi », et peut être souhaité. Il ne compte ni dans l'avancement, ni dans le récapitulatif, ni dans les
  notifications, et n'est dans aucun filtre d'état.
- R-1122 Couleur : la rareté de l'objet de la ligne. Classe : équipement, recette, quête, mandat, poisson, magie bleue ou bête dont aucune des classes n'est débloquée ; ce que
  toutes les classes peuvent prendre reste suivi. Extension : celle de la ligne ; débutée quand l'épopée y est arrivée, terminée quand l'épopée l'a finie, patchs compris (F93).
- R-1123 Une tenue n'est pas suivie si la règle vaut pour son extension, ou pour chacune de ses pièces.
- R-1124 Sans personnage, ou quand l'information manque, aucune règle ne s'applique.
- R-1125 Le pied de liste dit combien d'éléments montrés ne sont pas suivis ; son infobulle donne les règles.
- R-1128 Les règles de couleur ne valent que pour l'équipement (ce qu'une classe porte). Presque tous les objets qui débloquent une collection sont blancs : les compter coupait le suivi des
  montures, mascottes, coiffures, cartes, rouleaux… Les cinq options se nomment « Équipement blanc », etc.
- R-1127 Les fiches (articles d'un marchand, butin, récompenses, quêtes d'un PNJ…) ne montrent pas l'état d'un élément non suivi, comme pour un onglet non suivi (R-922).
- R-1126 Ce qui devient suivi n'est pas une nouvelle : aucune notification pour ce qui était déjà obtenu.

## F111. PNJ, suite

Demande de l'utilisateur le 2026-12-23. Ces règles l'emportent sur R-1100 et R-1102.

- R-1130 Deux numéros sont la même personne s'ils ont le même nom et : pour un nom propre (sans article dans au moins deux des feuilles `ENpcResident` française, anglaise et allemande, et avec au moins une lettre : « ??? » n'en est pas un), la même race, le même genre
  et le même peuple, ou le même modèle pour qui n'est pas humain ; pour un nom commun, le même visage et la même silhouette ; pour un nom commun sans visage, le même modèle et la même zone.
  Jamais sur le nom seul.
- R-1131 La ligne et la fiche réunissent tout : lieux (un par zone), fonctions, rôles, articles, monnaies, quêtes, cartes. L'extension est la première. Le filtre par région vaut pour chaque lieu.
- R-1132 Quatre colonnes, avec la coche de R-915, triables et filtrables : « Articles » (vend contre des gils), « Échanges » (contre une autre monnaie), « Quêtes », « Cartes ».
- R-1133 Liste des quêtes : sans titre de section, l'icône du type de quête devant le nom, et l'état (Verrouillée, Disponible, Terminée) quand les quêtes sont suivies.
- R-1134 La colonne « Prix » est alignée à droite ; l'état est juste avant elle (de même avant « Niveau » dans les quêtes d'un PNJ).
- R-1135 « Triple Triad » : lieu, règles (les règles régionales à la suite), mise, horaires, quêtes requises, chacun sur sa ligne, en lignes serrées (R-810), puis les cartes.
- R-1136 Les quatre colonnes de R-1132 sont affichées d'office, la catégorie est masquée d'office (elle dit la même chose). La colonne et le filtre des cartes s'appellent « Triple Triad ».
- R-1137 Horaires d'un affrontement : en vert quand l'heure d'Éorzéa est dans la plage (ou sans limite), en jaune à moins de 10 minutes réelles du début. Dans les fichiers actuels, aucun affrontement n'a de limite.
- I-1100 Chaque numéro nommé est dans une ligne et une seule.

## F112. Fin des instances et bouton « Retour »

Demande de l'utilisateur le 2026-12-23.

- R-1140 « Ailleurs » (R-751) devient « Complétion » dans un donjon, un défi, un raid ou une guerre des alliances qui n'a qu'un contenu : ce sont ses récompenses de fin. Le nom reste
  « Ailleurs » pour les donjons au trésor, sans fond, à embranchements et les zones d'exploration, où le butin vient d'ailleurs.
- R-1141 Les fenêtres « Détails », « Quête » et « Étapes » partagent un historique : le bouton de leur barre de titre ramène à la fiche précédente, dans sa fenêtre. Il n'est pas là quand
  il n'y a rien avant. Ouvrir une fiche depuis une liste recommence l'historique.
- I-1140 Revenir autant de fois qu'on a avancé ramène à la première fiche.

## F113. Lots des jeux de hasard

Demande de l'utilisateur le 2026-12-23.

- R-1150 Le jeu ne contient pas la liste des lots du « Kupo de la fortune » ni de la « Roue de la fortune cosmique ». Elle vient du Consolegameswiki, dans `MinigamePrize.csv` (`ItemId,ENpcResidentId,Type,Tier,Min,Max,Probability`) : par rang de prix
  (Kupo) ou par rareté (roue, une liste par zone).
- R-1151 Une fiche par jeu : une catégorie-bouton par rang, les lots avec leur état. On y arrive depuis les origines d'un objet et depuis la source d'une tenue.
- R-1153 La fiche du PNJ qui tient un jeu a une catégorie « Lots » : tous les lots, par jeu (par zone quand il en tient plusieurs) et par rang.
- R-1154 Coffres d'exploration (Eurêka, Croissant occulte) : `FieldOpCoffer.csv` de LuminaSupplemental, tel quel. Une fiche par zone et par sorte de coffre, une catégorie-bouton par métal,
  quantité et chance de chaque lot. Dans les origines d'un objet, une ligne par fiche, sous « Instance », avec les métaux qui le donnent.
- R-1155 `ItemSupplementExtra.csv`, au format de `ItemSupplement.csv` : ce que des contenants donnent et que LuminaSupplemental n'a pas encore, relevé dans le Consolegameswiki.
- R-1152 Un lot que le jeu ne connaît pas n'est pas montré.

## F114. Dates des événements

Demande de l'utilisateur le 2026-12-23.

- R-1160 Le jeu rattache une quête à un événement (`Quest.Festival`), mais ne dit pas quand il a lieu. `FestivalPeriod.csv` le dit : `FestivalId,Name,Start,End`, une ligne par édition,
  dates `AAAA-MM-JJ`, `FestivalId` 0 sans quête, `End` vide quand la fin est inconnue, non annoncée ou qu'il n'y en a pas. Même forme que les fichiers de LuminaSupplemental, pour y être
  proposé plus tard. Source : Consolegameswiki (« Event History » et la page de chaque événement) ; le festival est reconnu aux quêtes que cite la page, pas à l'ordre des numéros.
  En cas de désaccord d'un ou plusieurs jours, la page de l'événement l'emporte.
- R-1161 Le dernier jour d'un contenu est celui de sa source (événement et année, ou collaboration : sa dernière édition), de sa quête, ou de la quête que demande son haut fait. Inconnu
  si une des éditions n'a pas de fin.
- R-1162 Filtre global « Toujours exclure les contenus provenant d'événements saisonniers passés », inactif par défaut : comme R-1111, seulement si toutes les sources sont exclues ; passé
  dès le lendemain du dernier jour (UTC). Un contenu dont la date est inconnue reste. Avec le filtre de tous les événements, il est compté dans celui-ci.

## F115. Fiche des PNJ allégée

Demande de l'utilisateur le 2026-12-23.

- R-1170 Un prix en monnaie ou en objets est une suite d'icônes suivies d'un nombre, jamais coupée. Le nom est en infobulle ; un clic ouvre la fiche de la monnaie ou de l'objet. Les gils restent un nombre.
- R-1171 Un champ de recherche au-dessus des articles, des quêtes et des lots d'un PNJ : par nom, ou par monnaie à donner. Vidé quand la fiche change.
- R-1172 L'état d'une quête est dit par la couleur de son nom (vert : terminée ; jaune : disponible ou en cours ; rouge : verrouillée), en toutes lettres dans l'infobulle. Vaut pour les fiches, la suite de
  quêtes et l'onglet Quêtes, qui n'a alors plus de colonne « État ». Une option de l'apparence, inactive par défaut, l'écrit à la place.
- R-1173 Les quêtes cachées (F92) ne sont pas dans la fiche d'un PNJ, même sous « ??? ».
- R-1174 Dans la liste de souhaits, un titre n'a que la forme du personnage actif (R-295).

## F116. Contenus annexes

Demande de l'utilisateur le 2026-12-23.

- R-1180 Un onglet d'information, sans suivi, « Contenus annexes » : Diadème, Eurêka, Bozja, île de Lunule (avec leurs bases Gangos et Ville fantôme), Azurée, Félicité insulaire, exploration
  cosmique. Une ligne par zone. Les raids de Bozja restent dans l'onglet Raids. (D'abord deux onglets, réunis à la demande de l'utilisateur.)
- R-1181 Colonnes : le contenu, la quête qui débloque la zone, le niveau. Regroupement par contenu.
- R-1182 La fiche d'une zone garde en haut : contenu, niveau, région, quête de déblocage avec son état, et les raids de la zone, qui mènent à leur fiche.
- R-1183 Catégories-boutons, seulement celles qui ont un contenu : « Collections », « Articles » (une boutique tenue par plusieurs personnes n'est montrée qu'une fois), « Lots » (coffres, jeux de
  hasard, ALÉAS au butin connu), « Récolte » (récolte et pêche), « Quêtes » (celles qui y commencent), « PNJ ». Avec le champ de recherche de R-1171.
  La catégorie « PNJ » n'a pas d'intertitre : il répéterait le bouton.
- R-1184 « Collections » : les tenues et les lignes des onglets suivis dont une source est le contenu, avec leur état. Une source qui nomme une ou plusieurs zones du contenu ne vaut que pour elles ;
  une source qui n'en nomme aucune vaut pour toutes.

## F117. Emplacements des cartes aux trésors

Demande de l'utilisateur le 2026-12-23.

- R-1190 La fiche d'une carte aux trésors a une catégorie « Emplacements » : tous les endroits où le jeu peut placer son coffre (`TreasureHuntRank`, `TreasureSpot`).
- R-1191 Un choix de zone (avec le nombre d'emplacements), l'image de la carte du jeu et un coffre sur chaque emplacement. Une zone cachée par F92 n'y est pas.
  Avec une seule zone, son nom remplace la liste déroulante.
- R-1192 Le survol donne les coordonnées ; un clic ouvre la carte du jeu à cet endroit (R-626).

## F118. Lots, coffres et quêtes hors du journal

Demande de l'utilisateur le 2026-12-23.

- R-1200 La catégorie « Lots » est toujours là dans la fiche d'un PNJ, grisée quand il n'en a pas (l'emporte sur R-1153) ; de même pour les catégories d'une zone (l'emporte sur R-1183). Une colonne et un
  filtre « Lots » dans l'onglet PNJ, comme ceux de R-1132.
- R-1201 Un contenant dit combien de son contenu est obtenu : « 3 / 12 », rouge à zéro, jaune ensuite, vert quand tout l'est. Seul compte ce qui est suivi ; sans rien de suivi, pas d'état.
  Vaut dans les onglets d'objets, dans la fiche du contenant et partout où il est cité.
- R-1202 Un lien vers une quête qui n'est pas dans le journal du jeu, donc sans ligne dans l'onglet Quêtes, ouvre sa fiche. De même quand la fenêtre principale est fermée.

## F119. États par la couleur, horaires et météo

Demande de l'utilisateur le 2026-12-23.

- R-1210 R-1172 vaut pour tous les onglets, les tenues et toutes les fiches : la couleur du nom dit l'état, l'infobulle l'écrit (au-dessus de celle du jeu pour un objet), la colonne « État » disparaît. Le tri
  par état reste dans les filtres. Un compte (« 3 / 12 ») reste écrit. La même option remet les textes. La liste des pièces d'une tenue garde sa colonne : elle dit où est la pièce.
- R-1211 Un horaire est en vert quand il est en cours, en jaune quand il commence dans moins de 10 minutes réelles, durée réglable (5 à 30) dans l'apparence : affrontements de Triple Triad, carnet
  d'exploration, poissons.
- R-1212 De même pour la météo d'un poisson, et pour celle qui doit précéder, dans l'une des zones où il se pêche. La météo est calculée à partir de l'heure et de `WeatherRate`, sans rien demander au jeu.
- R-1213 Une colonne « Condition » dans l'onglet des hauts faits. Leur avancement n'est pas suivi : il faudrait le demander au serveur.
- R-1214 La fiche d'une pièce d'équipement donne les tenues dont elle fait partie ; un clic y mène.
- R-1215 Le champ de recherche des fiches dit seulement « Rechercher ».

## F120. Sous-onglets

Demande de l'utilisateur le 2026-12-23.

- R-1220 Des onglets proches n'ont qu'une entrée dans la colonne de gauche ; une barre au-dessus de la page passe de l'un à l'autre, chacun gardant ses filtres et ses colonnes. L'entrée rouvre le dernier
  montré. Un lien vers un élément ouvre le bon sous-onglet. « Contenus annexes » en a un par contenu (l'emporte sur R-1180).
- R-1221 « Autres objets » : Divers, Autre, Devises, Cristaux d'âme, Coffres et contenants (contenu connu), Cartes aux trésors. Les appâts sont sous Poissons, les rouleaux abîmés sous Orchestrion.
  Aucun n'a de suivi.
- R-1222 La fiche d'une zone n'a que les catégories dont une zone du même contenu a quelque chose : pas de « Récolte » pour Bozja (l'emporte sur R-1200).

## F121. Cartes des emplacements

Demande de l'utilisateur le 2026-12-23.

- R-1230 La catégorie « Emplacements » (F117) est aussi dans la fiche des monstres, des PNJ et des objets : récolte, pêche, monstres, ALÉAS, vendeurs, quêtes. Chaque repère a l'icône de ce qu'il
  montre, et son nom dans l'infobulle.
- R-1231 Dans la fiche d'un poisson, la carte est la première catégorie et remplace la liste des lieux (l'emporte sur R-774) ; seul un lieu sans position connue reste écrit.
- R-1232 Un monstre a tous ses emplacements connus (LuminaSupplemental, `MobSpawn`), 24 par zone au plus, bien répartis.
- R-1233 40 repères par carte au plus : les plus proches de même icône n'en font qu'un, qui donne les noms de tous.
- R-1234 La fiche d'une zone de contenu annexe a une carte de ce que disent ses autres catégories : PNJ, quêtes, ALÉAS, récolte et pêche. La position des coffres n'est pas dans les données.

## F122. Quêtes à faire pour une tenue, chasses au trésor

Demande de l'utilisateur le 2026-12-23.

- R-1240 Les recommandations disent quelles quêtes disponibles donnent tout ce qui manque encore à une tenue ; un clic ouvre la quête. Compte ce que la quête donne à coup sûr, contenu des coffres
  compris, pas une récompense à choisir. Ce que les règles de révélation cachent n'est pas dit.
- R-1241 Une carte au trésor dit à quel niveau de points de récolte elle se trouve (`GatheringItem`).
- R-1242 Une carte au trésor a une catégorie « Récompenses » : les donjons où mène son portail, dont la fiche donne le butin, puis ce qui, dans les collections, vient de cette carte.
  Les donjons ne sont pas dans les fichiers du jeu : la table est écrite à la main.

## F123. Sous-catégories dans la liste, cartes agrandies

Demande de l'utilisateur le 2026-12-23.

- R-1250 Les sous-onglets de F120 sont dans la colonne de gauche, sous leur onglet : en retrait, plus petits, en gris, le long d'un trait. Plus de barre au-dessus de la page (l'emporte sur R-1220).
  L'onglet du dessus montre ce qui n'est dans aucun de ses sous-onglets. « Contenus annexes » garde les contenus d'une seule zone : Diadème, Azur, île ; Eurêka, Bozja, Croissant et exploration
  cosmique ont leur sous-onglet.
- R-1251 La carte des emplacements s'agrandit jusqu'à 6 fois : molette autour de la souris, ou bouton « + » ; on la déplace en glissant ; un bouton rend la carte entière.
  La molette est lue par `ItemMenu`, seule classe qui peut lire un événement (R-98), sans membre de plus.
- R-1252 De plus près, les repères réunis par R-1233 se séparent.

## F124. Mobilier découpé, catégories repliables, aide de la carte

Demande de l'utilisateur le 2026-12-23.

- R-1260 « Mobilier » garde les meubles, les tables et les tapis ; en dessous : extérieur de maison (titres, toits, façades…), murs, sols et luminaires, mobilier de jardin, de table, mural, peintures.
- R-1261 Une flèche au bout d'une catégorie replie ou déplie ses sous-catégories ; c'est enregistré, tout est déplié au départ. Repliée, elle est l'entrée choisie quand la page montrée est l'une d'elles.
- R-1262 Près de la carte, un « ? » dont l'infobulle dit comment s'en servir remplace les boutons de R-1251. La carte entière revient en réduisant ou en changeant de zone.

## F125. Fiche des cartes aux trésors

Demande de l'utilisateur le 2026-12-23.

- R-1270 Une carte au trésor n'a que « Sources », « Récompenses » et « Emplacements » : ni recyclage ni éthérolyse, impossibles, ni « Utilisations », qui donnait le contenu du coffre. Ce contenu est
  dans « Récompenses », entre le portail et les objets de collection ; un objet n'y est pas deux fois (l'emporte sur R-1242).

## F126. Recyclage et éthérolyse selon le type

Demande de l'utilisateur le 2026-12-23.

- R-1280 Ni « Recyclage » ni « Éthérolyse » dans la fiche des devises, cristaux d'âme, coffres et contenants, éléments d'aéronef et de sous-marin, jardinage, teintures, matérias et peintures ; une
  demi-matéria garde « Recyclage ». Pas d'« Éthérolyse » pour le mobilier et les consommables. Ce qui s'obtient par recyclage reste dit dans « Sources » (l'emporte sur R-740 et R-823).

## F127. Fiches des objets revues, fiches des collections

Demande de l'utilisateur le 2026-12-23.

Demandes de l'utilisateur le 2026-12-23. Elles l'emportent sur R-753, R-823, R-1190, R-1221 et R-1250.
- R-1290 Ni « Utilisations » ni « Emplacements » pour le mobilier, les teintures, les matérias et le jardinage ; pas d'« Emplacements » pour les devises ni pour les coffres et contenants. Une demi-matéria garde « Utilisations » : elle ne sert que dans des recettes.
- R-1291 Une graine a « Récolte » : ce qu'elle donne une fois plantée.
- R-1292 Les cristaux d'âme n'ont plus d'onglet : ils sont dans « Autres objets », sans « Utilisations ».
- R-1293 Dans les contenus annexes, « Emplacements » s'appelle « Lieux ».
- R-1294 « Contenu » (coffres, sans titre « Contient »), « Récompenses » (cartes aux trésors) et « Utilisations » (devises) ont une recherche ; rien n'y est coupé à 200 lignes.
- R-1295 La fiche d'une pièce d'aéronef ou de sous-marin est directement sa fabrication à l'atelier de compagnie.
- R-1296 Les échanges sont en sections, une par PNJ ; le bouton du titre, une flèche vers la droite, ouvre sa page. Sans PNJ connu, une section « Échange » à la fin. Le titre d'un PNJ masqué (F92) ne le nomme pas.
- R-1297 Les sources masquées (« ??? ») d'une carte aux trésors ne sont pas montrées.
- R-1300 Fiche des hauts faits, titres, carnet d'exploration, orchestrion, emotes, coiffures, accessoires de visage et de mode, bardes, mascottes, cadres et bêtes : ce qu'en disent les feuilles du jeu, le texte
  sur plusieurs lignes, les sources ; « Sources » donne toutes les façons d'avoir l'objet qui débloque. L'avancement d'un haut fait n'est pas demandé au serveur.

## F128. Fiches de toutes les collections, toujours ouvertes

Demande de l'utilisateur le 2026-12-23.

Demandes de l'utilisateur le 2026-12-23. Elles l'emportent sur R-356, R-363, R-772, R-1293 et R-1300.
- R-1301 La fiche d'une collection a « Informations » (description) et « Sources » : toutes les façons d'avoir l'objet, puis les sources de la collection qu'elles ne disent pas déjà ; dans le doute, la source reste.
  L'indice du jeu sur un rouleau d'orchestrion y est aussi. Hauts faits, titres et carnet d'exploration n'ont pas ces boutons : leurs sources sont leurs informations.
- R-1302 Montures, cartes Triple Triad et cadres de portrait ont une fiche. Un cadre donne l'objet qui le débloque, ou le haut fait, la quête, la mission ou le PNJ qu'il demande (BannerCondition).
- R-1303 La fiche d'un titre ne dit plus s'il se place avant ou après le nom.
- R-1310 « Emplacements » s'appelle « Lieux » partout. Les appâts n'ont ni « Lieux », ni « Recyclage », ni « Éthérolyse » : aucun n'est recyclable.
- R-1311 La fenêtre de détails s'ouvre toujours ; sans rien à montrer, elle le dit.
- R-1312 Cartes et cadres : l'aperçu s'ouvre au survol, un clic ouvre la fiche. L'aperçu se place au-delà de la fenêtre ouverte à côté de la principale.

## F129. Fiches allégées, sources reliées au jeu

Demande de l'utilisateur le 2026-12-23.

Demandes de l'utilisateur le 2026-12-23. Elles l'emportent sur R-1300, R-1301, R-1302 et R-363.
- R-1320 Places des montures, famille et comportement des mascottes, Grande Compagnie des bardes : colonne (masquée au départ), filtre, tri et regroupement.
- R-1321 Une source écrite par la communauté (instance, monstre, ALÉA, quête, vente) est retrouvée dans le jeu par son nom anglais : nom traduit, icône, niveau, carte et page, dans les mêmes tableaux que
  les objets. Ce qui n'est pas retrouvé reste un texte, relié à ce qu'il cite si c'est connu (totem bleu, haut fait, joueur de cartes).
- R-1322 La page d'un objet qui débloque une ligne donne aussi, dans « Sources », ce que la collection en dit de plus.
- R-1323 Un cadre de portrait donne son objet, haut fait, PNJ, quête ou mission ; débloqué d'office, il le dit.
- R-1324 Le texte du jeu, avec son nom (« Description », « Condition » ou « Indice »), est après les champs d'en-tête, dans l'encart sombre des titres de colonnes. Les fiches de collection n'ont plus de catégories.
- R-1325 « Obtention » mène à l'objet qui débloque ; sans objet, les sources sont sous la description. Cartes et cadres : l'aperçu est dans la fiche.
- R-1326 Carnet d'exploration : les heures de la fiche sont vertes quand c'est le moment, jaunes juste avant.
- R-1327 Tout objet d'une liste de butin mène à sa page ; un coffre, à son contenu.
- R-1328 L'aperçu du survol s'ouvre à côté de la fiche, sauf pour la carte ou le cadre dont la fiche est ouverte : il se ferme alors.
- R-1329 Les champs d'en-tête de toutes les fiches sont en lignes serrées (R-810), sauf si le réglage « Resserrer les en-têtes des fiches » (Apparence, coché au départ) est décoché : ceux qui l'étaient déjà le restent.

## F130 — Expéditions

Demande de l'utilisateur le 2026-12-23.

- **R-1330** Un onglet « Expéditions » liste les secteurs des sous-marins puis des aéronefs (type, zone, rang), avec un filtre par zone. Le nom, la zone, le rang et la durée viennent du jeu ; le butin et l'ordre de déblocage de quatre fichiers de LuminaSupplemental (`SubmarineDrop`, `AirshipDrop`, `SubmarineUnlock`, `AirshipUnlock`), copiés tels quels. L'ancien Diadème n'y est pas. Un objet qui peut venir d'une expédition a cette origine : dans sa fiche, dans le filtre par origine et dans la colonne « Obtention ».
- **R-1331** La fiche d'un secteur : type, zone, rang, durée, secteur qui le débloque ; puis le butin par palier, avec les quantités connues et le prix de vente à l'unité chez un PNJ (rien pour ce qu'il ne reprend pas), et les secteurs qu'il débloque.

## F131 — Événements

Demande de l'utilisateur le 2026-12-23.

- **R-1332** Un onglet « Événements » liste chaque édition connue de `FestivalPeriod.csv`, la plus récente d'abord, avec son type (saisonnier, collaboration, Collection Mog Mog) et ses dates, et un filtre par année. Les noms viennent du journal du jeu ; pour une collaboration, celui de sa première quête ; à défaut, le nom anglais. L'icône est l'emblème de l'événement dans le journal, à ses proportions ; pour une Collection Mog Mog, son mémoquartz. Le numéro d'une ligne est tiré de son premier jour : ajouter une édition n'en change aucun autre.
- **R-1333** La fiche d'un événement : type, dates, état (à venir, en cours, terminé ; rien si la fin n'est pas connue) ; puis ses quêtes, les objets de collection qui le citent, et ses autres éditions.
- **R-1334** Une source d'événement mène à son édition. Quand elle ne dit pas l'année (collaborations, Collection Mog Mog), elle mène à la dernière et compte pour toutes.

## F132 — Liens des sources

Demande de l'utilisateur le 2026-12-23.

- **R-1336** Une source seulement écrite par la communauté mène à la page la plus précise que le jeu connaît : événement, donjon (y compris sans fond, à embranchements et raids de Bozja), vendeur, quête, ALÉA, secteur d'expédition, objet ou monnaie, puis zone du contenu. Un prix chez un vendeur connu devient une ligne d'échange ; il n'est pas répété si la fiche l'a déjà, et le texte reste entier quand il dit plus que le prix (rang, condition). Sans page : boutique en ligne, séries JcJ, missions des servants, campagnes.

## F133 — Largeur des fiches

Demande de l'utilisateur le 2026-12-23.

- **R-1335** La fiche d'un élément de collection est plus étroite (440 au lieu de 560) quand elle a peu à dire : pas de catégories, huit lignes au plus, et rien qui ne tienne dans cette largeur. Elle change de largeur en passant d'une fiche à l'autre et reste contre la fenêtre principale.

## F134 — Fiches de collection, retouches

Demandes de l'utilisateur le 2026-12-23.

- **R-1337** Une fiche de collection ne montre pas les moyens que le filtre anti-révélation cache (« ??? »), sauf si c'est tout ce qu'elle a à dire. La description perd les lignes sans aucun mot (le cri « . . . . . » de certaines montures). La fiche d'un titre ne répète plus ses deux formes selon le genre. La catégorie « Autre » des sources s'y appelle « Obtention ».

## F135 — Descriptions, sources en tableau, fiche des quêtes

Demandes de l'utilisateur le 2026-12-23.

- **R-1338** Une barde donnée par une aptitude de chocobo dit ce qu'il faut faire : le rang et la discipline du chocobo de combat (`BuddySkill`), et l'aptitude apprise.
- **R-1339** Les fiches des appâts, des rouleaux d'orchestrion (abîmés ou non), des mandats et des instances montrent la description du jeu, sous les champs d'en-tête. Au-dessus d'une liste, elle tient en six lignes ; le texte entier est au survol. Rien pour ce que le filtre anti-révélation cache.
- **R-1340** Une source écrite « nom - détail » par la communauté est mise en colonnes : nom et détail, ou marchand, lieu et prix quand elle finit par un nombre. Une longue phrase seule va à la ligne.
- **R-1341** La fiche d'une quête a en tête son icône, son nom et ses conditions ; l'enchaînement de quêtes est une catégorie à part, grisée pour une quête seule.

## F136 — Fiches : bestiaire, mascottes, cartes, descriptions

Demandes de l'utilisateur le 2026-12-23.

- **R-1342** Pour une chasse aux trésors aussi, le butin sans coffre ni boss est dans « Complétion ».
- **R-1343** Quand une catégorie de sources ne dit qu'une phrase, elle a l'aspect des descriptions, sous son titre.
- **R-1344** Une description (ou une phrase) tient en six lignes et défile au-delà ; elle n'élargit pas la fiche. Un réglage d'apparence masque les descriptions, pas les conditions ni les indices.
- **R-1345** La liste des cartes de Triple Triade a les colonnes haut, bas, gauche, droite et type, affichées d'office ; chacune se trie et se filtre. La valeur 10 s'écrit A.
- **R-1346** La quête qui donne un élément sans objet est en tête de sa fiche (« Obtention »). L'emote d'un panorama mène à sa fiche.
- **R-1347** La fiche d'une mascotte a une catégorie « Choc des mascottes » : PV, coût, attaque, défense, vitesse, type d'attaque, cibles de prédilection, technique et son coût, avec les mots du jeu.
- **R-1348** La fiche d'une bête de dresseur a en tête sa classe, son attaque automatique (avec le symbole du jeu pour un élément), et ses techniques d'assaut, de salve et d'assimilation (icône et nom, le détail au survol). La « taille » du bestiaire est le réglage d'affichage du joueur : elle n'est pas montrée.

## F137 — Fiche des quêtes enrichie

Demande de l'utilisateur le 2026-12-23.

- **R-1349** Sous le nom d'une quête, sa bannière quand elle en a une ; en tête, l'horaire quand elle en a un. Le texte du journal n'est jamais montré : il dévoile l'histoire. La réputation gagnée est dans les récompenses.

## F138 — Colonnes des mascottes et des bêtes

Demandes de l'utilisateur le 2026-12-23.

- **R-1350** Les données du Choc des mascottes (PV, coût, attaque, défense, vitesse, attaque auto, cibles de prédilection, technique, son type et ses points) sont des colonnes au choix de la liste des mascottes ; la classe, l'attaque auto, l'assaut, la salve et l'assimilation sont des colonnes affichées d'office de celle des bêtes. Toutes se trient, se filtrent et regroupent.
- **R-1351** Les informations d'une quête (départ et nature) sont en tête, sans catégorie ni titres ; pas d'objectifs. La bannière a le cadre du journal du jeu.
- **R-1352** Dans la liste des bêtes, une technique a son icône devant son nom et l'infobulle d'action du jeu au survol de sa case ; l'attaque auto a le symbole de son élément devant son nom. Le reste de la ligne garde son propre comportement.
- **R-1353** Un regroupement sans libellé à lui porte le nom de son filtre (« Par classe », « Par PV ») ; seul le premier choix s'appelle « Aucun ».
- **R-1354** L'attaque auto d'une bête qui n'est pas d'un élément (contondant, perforant, tranchant, magie) a le symbole de la police du jeu devant son nom, dans la liste et dans la fiche.
- **R-1355** Masquées au départ, toujours proposées dans le choix des colonnes : Source et Détail des bêtes et des cartes de Triple Triade, Catégorie et Détail des hauts faits, Rouleau abîmé des rouleaux d'orchestrion.
- **R-1356** Une carte de Triple Triade sans type est « Normale », dans la liste, le filtre, le regroupement et la fiche.

## F139 — Listes et fiches, demandes du 23 au soir

Demandes de l'utilisateur le 2026-12-23, développées le 2026-12-24.

- **R-1357** Le type d'une carte de Triple Triade a son symbole (celui que le jeu dessine sur la carte) devant son nom, dans la liste et en tête de la fiche. « Normale » n'a pas de symbole.
- **R-1358** La liste des emotes a aussi celles que tout personnage connaît dès le départ (sans déblocage, avec une commande et une place dans la liste du jeu). Elles sont « obtenues » dès qu'un personnage est connu, leur source est « Disponible d'office », et elles ne comptent pas dans l'avancement. L'emporte sur R-140.
- **R-1359** La fiche d'une coiffure montre son image sous la description, carrée, à la taille que le jeu fournit.
- **R-1360** Rien de ce qui se porte (armes, outils, armures, accessoires) n'a la catégorie « Éthérolyse » : aucun de ces objets ne s'éthérolyse dans les données du jeu.
- **R-1361** Un objet n'est éthérolysable (colonne, filtre, fiche) que si l'on connaît au moins un résultat. Cinq matériaux (Origan, Terreau noir, Sauge sclarée, Mauve des vents, Perlite) sont marqués ainsi par le jeu sans qu'aucun résultat ne soit connu.
- **R-1362** Dans les sources d'une tenue, chaque monnaie d'un prix est à part, après le marchand : son icône, le total et son nom ; un clic mène à la fiche de cette monnaie, le reste de la ligne mène au marchand. Au-delà de deux monnaies, le prix n'est pas dit (R-994). Sans l'objet de la monnaie, le prix reste un texte.
- **R-1363** Le jardinage a une colonne « Récolte », affichée d'office : l'objet que donne une graine, son icône, et son infobulle au survol de la case. Une graine qui peut donner plusieurs objets a leurs noms, sans icône. La colonne se trie et se filtre.
- **R-1364** Dans les listes d'objets, le nom de ce qui contient d'autres objets est en vert quand tout ce qu'il contient, parmi ce qui est suivi, est obtenu. De même pour une carte au trésor et les récompenses de sa fiche ; la liste dit aussi combien en sont obtenues. Rien n'est vert quand rien n'est suivi.

## F140 — Colonne de gauche et contenus annexes

Demandes de l'utilisateur le 2026-12-23, développées le 2026-12-24.

- **R-1365** Les sous-onglets restent en retrait, sans trait à leur gauche. Une catégorie se replie par un bouton rond du jeu (flèche à droite : repliée ; flèche en bas : dépliée). L'emporte sur R-1250 et R-1261 pour l'aspect.
- **R-1366** Les contenus annexes sont dans la partie haute de la colonne de gauche et des réglages d'ordre, après les titres : on y suit des récompenses. Ils n'ont pas d'état pour autant : ni progression globale, ni souhaits, ni notifications.
- **R-1367** Chaque ligne des contenus annexes a une colonne « Récompenses » : obtenues / total, parmi les lignes de collection de sa fiche (R-1183) qui sont suivies. Elle se trie par part obtenue. Vide quand rien n'est suivi ou connu. Complète R-1181.

## F141 — Événements par nom

Demande de l'utilisateur le 2026-12-23, développée le 2026-12-24. L'emporte sur R-1332 à R-1334.

- **R-1368** Une ligne par nom d'événement, toutes ses éditions ensemble, la plus récente en premier ; le nom n'a plus l'année. Les éditions d'une même fête sont réunies même quand le jeu ne nomme pas les plus anciennes. Les Collections Mog Mog sont une seule ligne. Le numéro de la ligne est celui de sa première édition : une nouvelle édition ne le change pas.
- **R-1369** Colonnes : type, années (« 2013-2026, 2010 », les plus récentes d'abord), dates de la dernière édition. L'année est celle que porte le nom de l'édition (la Nouvelle année qui commence le 31 décembre 2010 est celle de 2011). Le filtre et le regroupement par année trouvent un événement par chacune de ses années.
- **R-1370** En tête de la fiche : le type, puis toutes les éditions, la dernière d'abord (année, dates, titre d'une Collection Mog Mog, « En cours » ou « À venir »). Un clic en choisit une, sans changer de page ; elle est surlignée, et ce qui est en dessous (quêtes, objets de collection) est le sien. Au départ c'est la dernière, ou celle que nomme la source d'où l'on vient. Une édition dont on ne sait rien le dit.

## F142 — Une tenue entière en récompense de quête

Demande de l'utilisateur le 2026-12-24.

- **R-1371** Dans les récompenses d'une quête, les pièces d'une même tenue, quand la quête les donne toutes, font une seule ligne « Tenue » à la place de la première : icône et nom de la tenue, son état dans l'onglet des tenues ; un clic ouvre son détail. S'il manque une seule pièce, les pièces restent une par une.
- **R-1372** Ne compte que ce que la quête donne à coup sûr. Des pièces au choix, selon le sexe ou selon un cas ne font pas une tenue. Ce qui dépend du métier est vu métier par métier, et la ligne garde le nom du métier.
- **I-1371** Rien n'est perdu ni dit deux fois : chaque pièce est dans une seule tenue (la plus grande d'abord), ou reste une ligne ; ce qui n'est pas une pièce ne change pas, ni l'ordre.
- **R-1373** Une pièce donnée en plusieurs exemplaires reste une ligne : la tenue ne dirait pas combien. Une « tenue » d'une seule pièce n'en est pas une.

## F143 — Retours du 2026-12-24 sur les fiches et les listes

Demandes de l'utilisateur le 2026-12-24.

- **R-1374** Ce qui reste en tête d'une fiche de collection n'élargit plus la fenêtre (R-1335) : un nom trop long y est coupé par « … », son texte entier dans l'infobulle.
- **R-1375** Une ligne de collection sans objet dont la seule source ne dit qu'un lieu ou un nom l'a en tête, sur la ligne « Obtention » : la catégorie, puis le texte entre parenthèses quand il dit autre chose. Pas de section pour elle. Une source avec un vendeur, un prix ou une phrase garde son tableau.
- **R-1376** L'image d'une coiffure est toujours en dernier dans sa fiche, sous les sources s'il y en a.
- **R-1377** Ni une arme, ni un outil, ni une armure n'a la catégorie « Lieux » : elle ne montrait que les marchands, dont la fiche a déjà la place. L'emporte sur R-1190 et R-1230.
- **R-1379** Dans Jardinage, les colonnes « Type » et « Obtention » sont masquées au départ, toujours proposées dans le choix des colonnes. Ce que le joueur a déjà choisi ne change pas.
- **R-1380** Un événement sans dernier jour connu le dit : « 28/10/2026 - fin non annoncée », et il est « En cours » dès qu'il a commencé. Les trois collaborations dont le contenu est resté dans le jeu (Rathalos, GARO de 2022, Arkveld) n'ont pas de fin : « Depuis le 07/08/2018 », « Permanent ». Aucune date n'est supposée.
- **R-1381** Tant que Ctrl, Alt ou Maj est enfoncé, le nom en tête d'une fiche est suivi de son identifiant dans le jeu : « [Item 21800] », « [Mount 45] » ; quand la fiche est celle d'autre chose que l'objet montré, les deux. Vaut pour la fenêtre des détails, celle des quêtes et le détail d'une tenue. Les touches sont seulement lues.
- **R-1382** Les sources d'une tenue ont la même présentation que celles d'un objet : une section par façon, avec ses colonnes. Un vendeur a son nom, son lieu dans l'infobulle, puis le prix de toute la tenue en icônes et en nombres : l'infobulle d'une icône nomme la monnaie, un clic ouvre sa fiche. Quatre monnaies au plus ; au-delà le prix n'est pas dit. L'emporte sur R-990, R-994 et R-1362 pour la présentation.
- **R-1383** Ce que disent les textes de la communauté mène à sa page comme ailleurs (R-1336) : événement, quête, mission, vendeur. Une boutique en ligne n'est dite qu'une fois, sur la ligne « Obtention », comme toute source qui ne dit que le nom de sa catégorie.

## F144 — De la coiffeuse mirage au bahut personnel

Demande de l'utilisateur le 2026-12-24 (« en faisant attention aux doublons bien sûr »).

- **R-1390** Les recommandations ont une rubrique « À passer de la coiffeuse au bahut » : chaque objet posé seul dans la coiffeuse et que le bahut accepte, une ligne par objet, avec la tenue dont il est une pièce s'il y en a une.
- **R-1391** Un objet de la coiffeuse déjà dans le bahut est un doublon : il est dans « Peut être retiré », pas dans cette rubrique. Une pièce enregistrée dans une tenue de la coiffeuse n'est pas proposée : il faudrait défaire la tenue.
- **R-1392** Rien n'est conseillé tant que la coiffeuse ou le bahut n'a pas été lu : un doublon ne pourrait pas être vu. La coiffeuse est un des lieux examinés, réglable comme les autres, activé au départ.

## F145 — Les quêtes qui donnent des tenues

Demande de l'utilisateur le 2026-12-24 (« identifier en masse toutes les quêtes qui donnent des tenues »).

- **R-1395** L'onglet des quêtes a un filtre « Récompenses », qui est aussi un regroupement et une colonne : « Tenue entière » quand la fiche de la quête montre une ligne « Tenue » (F142), « Tenue dans un coffre » quand un coffre donné contient toutes les pièces d'une tenue.
- **R-1396** Une quête qui a plusieurs versions répond pour toutes ; ce qui n'est pas donné à coup sûr (au choix, selon un cas) ne compte pas ; une quête sans tenue n'a pas de réponse.

## F146 — Donjons : renforts et salle des novices

Demandes de l'utilisateur notées le 2026-12-23.

- **R-1400** Donjons et défis ont un filtre et une colonne « Renforts » (nom du jeu pour les alliés PNJ), répondus par oui ou non d'après la feuille `DawnContent`. La fiche d'une mission qui les accepte le dit. L'onglet des raids, où aucune ne les accepte, n'a pas ce filtre.
- **R-1401** Les exercices de la salle des novices (`ContentType` 20) sont dans l'onglet des donjons, avec leur propre type. Aucune quête ne les ouvre : ils sont toujours débloqués. Ils comptent dans l'avancement quand le jeu les dit terminés. L'outil de mission ne les propose pas.

## F147 — Vents éthérés

Demande de l'utilisateur notée le 2026-12-23 : un onglet, une ligne par carte, une fiche avec la carte et les vents, d'une autre icône une fois débloqués ; compte dans l'avancement global.

- **R-1405** Une ligne par zone de `AetherCurrentCompFlgSet` qui a au moins un vent, par extension puis dans l'ordre du jeu ; région, extension, et nombre de vents débloqués sur le total. La ligne est obtenue quand tous ses vents le sont. L'onglet est suivi et compte dans l'avancement global.
- **R-1406** La fiche a deux pages. « Détails » : les quêtes qui en donnent un, avec leur état ; les vents de terrain ne sont que sur la carte (demande de l'utilisateur du 2026-12-27). « Emplacements » : la carte, avec un cristal vert pour un vent de terrain, un point de quête au départ d'une quête, et une coche pour ceux déjà débloqués.
- **R-1407** L'état vient de `IUnlockState.IsAetherCurrentUnlocked`, rien d'autre n'est lu en mémoire. Sans personnage, les vents sont listés sans état et sans coche. La place d'un vent de terrain vient des fichiers de zone du jeu (`EObj` dont `Data` est le vent) ; un vent sans place connue reste dans la liste, sans coordonnées.

## F148 — Objets précieux

Demande de l'utilisateur notée le 2026-12-23 : un onglet pour les objets précieux. Une première version listait à tort les objets-clefs des quêtes (`EventItem`) : dans le jeu, « Objets précieux » est le menu des souvenirs (« Collection » en anglais).

- **R-1410** Onglet « Objets précieux » : les lignes nommées de `McGuffin`, dans l'ordre du menu du jeu, avec leur icône. Depuis le 2026-12-27 (demande de l'utilisateur), il n'est plus suivi : il est dans la partie basse de la barre, avec les onglets d'information (R-724), et ne compte plus dans l'avancement global.
- **R-1411** L'état n'est plus lu ni montré. Le jeu ne dit pas d'où vient un objet : aucune source n'est inventée.

## F149 — Bestiaire

Demande de l'utilisateur notée le 2026-12-23 : suivre le bestiaire d'A Realm Reborn (à ne pas confondre avec les bêtes du dresseur).

- **R-1415** Onglet « Bestiaire », suivi : une ligne par page de `MonsterNote` qui a une cible (« Gladiateur 01 »), par classe puis par compagnie, dans l'ordre du jeu ; colonnes : classe ou compagnie, lieux, rang (dix pages par rang). Les pages des grandes compagnies comptent dans l'onglet mais pas dans l'avancement global : un personnage n'est que dans une compagnie à la fois.
- **R-1416** Une page est faite quand le personnage a dépassé son rang, ou quand, à ce rang, chaque cible a son compte. Un rang impossible ne dit rien. Une page faite le reste (cache F17).
- **R-1417** La fiche donne la classe, le rang, et un tableau des cibles : monstre (cliquable), tués sur demandés, lieu ; sans personnage, seulement le nombre demandé. Une page « Lieux » montre sur la carte les endroits connus de ces monstres dans la zone demandée, cochés une fois le compte atteint.
- **R-1418** La lecture passe par `GameStateReader` : `MonsterNoteManager` (instance, rang et comptes), lecture seule, ajoutée à la liste permise pour cette demande.

## F150 — Retouches des fiches et des cartes

Demandes de l'utilisateur du 2026-12-24.

- **R-1420** Dans la fiche d'une instance, un titre « Récompenses » précède le nombre d'objets obtenus et les listes d'objets, dans chaque page.
- **R-1421** Dans les fiches d'Eurêka et de Bozja, la page « Lots » s'appelle « ALEAs » : ce sont eux qui donnent tout ce qu'elle montre. Les autres contenus gardent « Lots ».
- **R-1422** Sur les cartes du plugin, une personne a l'icône 60403 et un monstre l'icône 60401, choisies par l'utilisateur ; un marchand garde la sienne (60412). Le drapeau (60561) ne reste que pour un lieu qui n'est ni une personne ni une chose connue.
- **R-1423** Tant que Ctrl, Alt ou Maj est enfoncé (R-1381), le numéro est seul, sans le nom technique de son type, en plus petit et en gris. C'est celui de l'objet quand la fiche est celle d'un objet, sinon celui de la fiche. Il suit le nom ; quand il n'a pas la place, il va en bas à droite du titre.
- **R-1424** (dans la fiche depuis F156) Dans la page « Sources » d'une tenue, chaque ligne a les interactions des autres fiches : infobulle, clic, menu du clic droit avec « Copier le nom ». La liste est remplie de nouveau quand elle devient visible : le jeu ne cherche qu'à ce moment ce qui peut être survolé ou cliqué.
- **R-1425** Quand le réglage « Toujours exclure les contenus liés au genre opposé » est actif, les tenues et les pièces réservées à ce genre ne sont plus dans les listes de récompenses : instances, ALEAs, coffres, cartes au trésor, événements, contenus annexes, mandats, monstres, lots et quêtes. Elles ne comptent pas non plus dans « Obtenus ». Une tenue n'est retirée que si toutes ses pièces sont réservées. Sans personnage, rien n'est retiré. Les marchands et les sources gardent tout.

## F151 — Événements : ce qui est obtenu

Demande de l'utilisateur du 2026-12-24.

- **R-1430** Dans l'onglet « Événements », le nom est vert quand toutes les récompenses suivies de toutes les éditions sont obtenues, jaune quand certaines le sont, et garde sa couleur sinon. Une édition sans récompense connue ne compte pas ; un événement sans aucune récompense connue n'a pas de couleur.
- **R-1431** Dans la fiche, chaque édition de la liste suit la même règle avec ses seules récompenses. Une récompense dont la source ne dit pas l'année compte pour chaque édition où la fiche la montre. « En cours » et « À venir » restent écrits.

## F152 — Écouter un rouleau d'orchestrion

Demande de l'utilisateur du 2026-12-24.

- **R-1435** La fiche d'un rouleau d'orchestrion a un bouton à droite de son nom : il lance la musique, puis l'arrête. Son icône et son infobulle disent ce que fera le prochain clic. Aucune musique ne part sans un clic.
- **R-1436** La musique s'arrête dès que la fenêtre se ferme ou se cache, quand une autre fiche s'affiche et quand le plugin s'arrête. Le plugin n'arrête que ce qu'il a lancé.
- **R-1437** Exception à la lecture seule, limitée à la classe `RollPlayer` et à deux fonctions du jeu, `OrchestrionManager.PlaySample` et `StopSample` : l'extrait que le jeu joue dans sa propre liste, sur le seul poste du joueur. `PlayTrack`, qui peut écrire au serveur, reste interdit partout. Contrôlé par l'analyse de la DLL.

## F153 — Chercher un nom dans une autre langue

Demande de l'utilisateur du 2026-12-24 : jouer en français et trouver un objet par son nom anglais.

- **R-1440** La recherche des onglets, des tenues (et de leurs pièces), de la liste de souhaits, des recommandations et des fiches trouve aussi une ligne par son nom dans les trois autres langues du jeu. La ligne garde son nom dans la langue du client. Mêmes règles que la recherche ordinaire (casse, accents, texte vide).
- **R-1441** Les noms des autres langues viennent de la table des noms (R-1482), quand l'option est active (R-1490) ; sinon la recherche se fait dans la langue du client. La recherche n'en garde pas de copie (R-1513).

## F154 — Fiches dans une autre langue

Demande de l'utilisateur du 2026-12-24.

- **R-1445** La fenêtre des fiches et celle des quêtes ont dans leur barre de titre quatre boutons, J, E, D et F (japonais, anglais, allemand, français). Celui de la langue du client est choisi à l'ouverture. Un clic affiche dans cette langue les textes de la fiche : titre, noms et descriptions du jeu, sources. L'interface du plugin (libellés, boutons, états, catégories) reste dans la langue du client (R-1491). Les infobulles d'objet dessinées par le jeu restent dans la langue du client.
- **R-1446** Le choix est ponctuel et n'est pas enregistré. Il reste tant qu'on passe d'une fiche à une autre, et revient à la langue du client quand la fenêtre est fermée. La liste de la fenêtre principale ne change pas de langue.
- **R-1447** Une autre langue est lue en arrière-plan : la fiche garde sa langue jusque-là. Seul le dernier choix compte. Les langues lues sont gardées tant qu'une fiche est ouverte (R-1471). Si la lecture échoue, le choix revient à la langue du client.
- **R-1448** Les réglages « Divulgâcher » valent dans toutes les langues : les noms des zones cachées sont aussi retirés des textes d'une autre langue.
- **R-1449** Changer de langue ne change pas le contenu d'une fiche : ce qui s'obtient dans une zone est ce que trouve la langue du client, car le texte des sources n'est pas aussi précis dans toutes les langues.

## F155 — Quêtes qui ne sont plus accessibles

Demande de l'utilisateur du 2026-12-24.

- **R-1450** Une quête sans lieu (`Quest.IssuerLocation` à 0) a été retirée du jeu : jamais « Disponible », ni comptée, ni listée, sauf si elle est faite. Elle ne vaut plus comme prérequis à faire.
- **R-1451** Une quête non faite dont l'événement est terminé (R-1161, dès le lendemain du dernier jour, UTC) est dite « Plus accessible » au lieu de « Verrouillée », dans l'onglet, les fiches et les enchaînements. Une quête dont la fin de l'événement est inconnue, ou qui reste dans le jeu, garde son état.

## F156 — Fiche d'une tenue

Demande de l'utilisateur du 2026-12-24. Remplace le panneau de droite de l'onglet Tenues (R-286, R-990, R-1032, R-1424) ; ses pièces ne se trient plus (R-1020).

- **R-1460** Une tenue a une fiche, dans la fenêtre des autres fiches : icône, nom, infobulle, numéro, retour, boutons de langue. La liste des tenues prend toute la largeur ; un clic sur une ligne ouvre sa fiche et la ligne reste en surbrillance.
- **R-1461** En haut de la fiche : l'état et les pièces obtenues (R-376), puis ce qui reste à ranger. Rien de cela quand les tenues ne sont pas suivies ou sans personnage ; « Non suivi » pour une tenue écartée du suivi (R-1121).
- **R-1462** Deux boutons, « Pièces » et « Sources ». Le choix reste d'une tenue à l'autre et n'est pas enregistré.
- **R-1463** Les pièces sont un tableau : nom, emplacement, où elle est. Le nom est vert (obtenue), jaune (à ranger, ou dans une autre tenue) ou rouge (manquante) ; une pièce qui ne compte pas n'a pas de couleur. Un clic ouvre la fiche de la pièce. L'étoile de souhait est au bout de la ligne, aux conditions de R-303.
- **R-1464** Tout lien vers une tenue ouvre sa fiche : souhaits, recommandations, quêtes, zones, événements, étapes. Depuis une autre fiche, le retour y ramène.

## F157 — Changer de langue sans ralentir le jeu

Demande de l'utilisateur du 2026-12-24 : le jeu se figeait à chaque changement de langue.

- **R-1470** Une langue ne refait pas le catalogue : les fiches se servent de celui du client, par identifiant, et des feuilles de l'autre langue sans rouvrir les fichiers du jeu. Le graphe des quêtes retient les quêtes requises au lieu de les recalculer.
- **R-1473** Les noms que le catalogue garde en texte (zones, personnages, quêtes, instances…) sont remplacés par ceux de l'autre langue. Quand la ligne porte un identifiant, son nom est celui de la même ligne de la feuille. Sinon, il est cherché par son texte : le texte entier d'abord, puis chaque partie d'un texte composé. Un texte déjà dans l'autre langue, inconnu, ou un nombre, reste tel quel. Les liens gardent leur nom : ils mènent à la fenêtre principale. Les noms cachés le sont après ce remplacement (R-1448).
- **R-1471** Chaque langue lue est gardée tant qu'une fiche est ouverte (R-1515) : y revenir est immédiat. La fiche garde sa langue tant que la suivante n'est pas prête. Une lecture commencée se termine et sert plus tard, même si un autre choix a été fait. Une seule lecture à la fois : la suivante commence quand la précédente est finie, pour le dernier choix d'abord.
- **R-1472** La fiche ne change de langue qu'une fois tout ce dont une page a besoin préparé en arrière-plan : le premier affichage n'attend aucune lecture en cours.

## F158 — Une table des noms, par identifiant

Demande de l'utilisateur du 2026-12-24 : « identifiant → nom FR, nom JP, nom EN, nom DE », préparée au lancement, pour que le changement de langue soit immédiat.

- **R-1480** Une table donne, pour une feuille et un numéro de ligne, le nom dans la langue du client et dans les langues demandées (R-1511). Elle est construite en arrière-plan. Le même numéro dans deux feuilles désigne deux choses. Les événements y sont aussi, par leur numéro du calendrier.
- **R-1481** Un nom d'une fiche est pris par l'identifiant que porte sa ligne : quête, page liée, objet, zone du lieu, monnaie, puis la page qui contient la ligne. Le métier d'un personnage est pris de même. Le numéro ne sert que si le texte est bien le nom de cette ligne dans la langue du client. Sans identifiant, le nom est cherché par son texte dans la même table (R-1473).
- **R-1482** Les lignes des onglets se cherchent dans les autres langues par la même table (R-1441), dès qu'elle est prête (R-1512). Tant qu'elle ne l'est pas, la recherche se fait dans la langue du client.
- **R-1483** Ce qui ne dépend pas de la langue (origines, marchands, usages, liens des sources) n'existe qu'une fois ; ses textes sont lus par numéro dans la langue de la fiche.
- **R-1484** Abandonnée le 2026-12-27 (F161) : les autres langues ne sont plus préparées au lancement.

## F159 — Les autres langues en option

Demande de l'utilisateur du 2026-12-24 : la mémoire utilisée est trop grande pour une fonction toujours active ; l'interface ne doit pas changer de langue, seulement les textes.

- **R-1490** Un réglage général, désactivé par défaut, active les autres langues : boutons J, E, D et F des fiches et recherche par les noms des autres langues. Sous le réglage, un texte dit ce qu'il apporte et ce qu'il coûte (mémoire, attente au premier usage).
- **R-1491** Les libellés du plugin sont toujours dans la langue du client. Un texte qui est un libellé du plugin n'est pas remplacé, sauf si l'identifiant de sa ligne dit que c'est un nom du jeu.
- **R-1492** Désactivé, rien n'est lu ni gardé pour les autres langues et les boutons sont cachés. Le réglage agit aussitôt : l'activer montre les boutons sans rien lire (R-1510), le désactiver rend la fiche à la langue du client, abandonne la lecture en cours et libère ce qui a été lu.

## F160 — Zenith : reprendre les données de Collection Tracker

Demande de l'utilisateur du 2026-12-27 : le plugin s'appelle désormais Zenith. Le nom interne décide de l'emplacement des réglages : ils sont repris sous le nouveau nom.

- **R-1500** Au lancement, si Zenith n'a pas encore de réglages et que ceux de Collection Tracker existent, ils sont copiés sous le nouveau nom avec les fichiers de son dossier (possessions et déblocages de chaque personnage, position des fenêtres). Les anciens fichiers ne sont ni modifiés ni supprimés.
- **R-1501** Dès que Zenith a ses propres réglages, plus rien n'est repris. Un fichier déjà présent dans le dossier de Zenith n'est jamais remplacé.
- **R-1502** L'ancien nom n'est remplacé que là où il désigne le plugin : les types enregistrés dans les réglages (`$type`) et les noms des fenêtres. Toute autre valeur est reprise telle quelle, même si elle contient l'ancien nom.
- **R-1503** Les réglages sont écrits en dernier : une reprise interrompue recommence au lancement suivant. Un fichier illisible est laissé de côté et signalé, sans empêcher la reprise des autres ni le lancement.
- **I-1500** Reprendre des réglages change seulement les `$type` : mêmes champs, même ordre, mêmes valeurs. Convertir deux fois revient à convertir une fois.
- **R-1504** Le nom affiché est « Zenith », sans accent, dans toutes les langues. La commande est `/zenith` ; `/ctracker` et `/collectiontracker` restent acceptées et font de même.

## F161 — Des langues plus légères

Demande de l'utilisateur du 2026-12-27 : un chargement plus rapide et moins de mémoire. Il accepte une attente d'environ 0,7 s au premier clic sur une langue.

- **R-1510** Rien n'est lu au lancement ni quand l'option est activée. Une langue est lue au premier clic sur son bouton.
- **R-1511** La table des noms ne contient que ce qui est demandé : la langue du client et celle de la fiche, ou toutes pour la recherche. Une table qui contient déjà les langues demandées sert de nouveau. Deux tables ne sont jamais lues en même temps. Une lecture qui a échoué est recommencée à la demande suivante.
- **R-1512** Les noms des autres langues sont lus pour la recherche à la première recherche non vide, si l'option est active.
- **R-1513** La table garde chaque texte une seule fois, en UTF-8, et ne le relit qu'à la demande. La recherche se sert de la table : elle ne retient que la place de chaque ligne d'onglet.
- **I-1510** La table compacte répond toujours comme un dictionnaire ordinaire : par numéro, par texte, par ligne d'onglet, et pour savoir si un texte est déjà traduit.
- **R-1514** Les fiches d'une langue sont préparées pendant la lecture de ses noms. Elles ne sont montrées qu'une fois les deux prêts : le jeu n'attend jamais.
- **R-1515** Quand la dernière fiche se ferme, les langues gardées et leurs tables sont libérées. Une lecture en cours se termine, et n'est gardée que si une langue est de nouveau choisie. Les noms lus pour la recherche restent jusqu'à la désactivation de l'option.
- **R-1516** Après une libération (fiches fermées ou option désactivée) et après une lecture, le nettoyage de .NET est demandé en arrière-plan, sans bloquer le jeu. Rien n'est demandé au lancement ni à la fermeture du plugin.

## F162 — Voir la mémoire utilisée par les langues

- **R-1520, R-1521** *(abandonnées le 2026-12-27 à la demande de l'utilisateur : une estimation de la mémoire n'est pas assez utile.)*
- **R-1522** Dans les paramètres, *Général* et *Notifications* défilent dès que leur contenu dépasse la fenêtre, jusqu'à la dernière ligne (même cause que R-865).

## F163 — Chargement d'une langue visible

- **R-1530** *(abandonnée le 2026-12-27 : le réglage de R-1490 reste, désactivé par défaut.)*
- **R-1531** Pendant la lecture d'une langue, « Chargement… » est écrit à côté des boutons J, E, D et F, et les quatre sont inactifs. Ils reviennent dès la fin de la lecture, réussie ou non. Une langue déjà lue ne les bloque pas.
- **R-1532, I-1530** *(abandonnées, comme R-1520.)*

## F164 — Commandes spéciales

Demande de l'utilisateur du 2026-12-24, reprise le 2026-12-27 : suivre les PNJ des commandes spéciales, avec l'avancement de leur rang de satisfaction.

- **R-1540** Onglet « Commandes spéciales », suivi : une ligne par PNJ de `SatisfactionNpc`, dans l'ordre du jeu, avec son icône. Colonnes : région, extension, rang (« 3 / 5 ») et points vers le rang suivant (« 120 / 780 », vide au dernier rang).
- **R-1541** Trois états : « Verrouillé » (rang 0), « En cours », « Au maximum » (dernier rang). Seul « Au maximum » compte comme obtenu. Le filtre d'état propose ces trois états.
- **R-1542** Pour un onglet à rangs, la dernière lecture remplace la précédente au lieu de s'y ajouter : si un patch ajoute un rang, une ligne « Au maximum » redevient « En cours ». Sans lecture, le cache garde ce qu'il sait.
- **R-1543** La fiche donne le rang, les points, les livraisons de la semaine, le niveau, la quête qui débloque, cliquable, et le lieu ; puis un tableau des rangs : ce qu'il faut pour atteindre chacun et ce qu'il donne. Les rangs atteints sont colorés. Une ligne mène à la fiche du PNJ, une page « Lieux » à la carte.
- **R-1544** Un rang impossible (négatif) ne dit rien ; un rang au-delà du dernier vaut le dernier ; les points restent entre 0 et ce qui est demandé.
- **R-1545** La lecture passe par `GameStateReader` : `SatisfactionSupplyManager` (instance, points, rangs, livraisons), lecture seule, ajoutée à la liste permise pour cette demande. Une lecture où tout vaut zéro est ignorée : le jeu n'a rien chargé, ou il n'y a rien à dire.
- **I-1540** Une ligne est au plus dans un état, et « Au maximum » n'a jamais de rang suivant.

## F165 — Tribus

Demande de l'utilisateur du 2026-12-24, reprise le 2026-12-27 : suivre les tribus alliées, avec leur icône et l'avancement de la réputation. Même fonctionnement que F164 (R-1540 à R-1544).

- **R-1550** Onglet « Tribus », suivi : une ligne par tribu de `BeastTribe`, avec son emblème, par extension puis dans l'ordre du jeu. Le dernier rang est celui de la feuille : 4 pour les premières, 7 pour les Ixali, 8 pour les autres. Une tribu dont le jeu donne un rang plus haut que le dernier est « Au maximum ».
- **R-1551** La fiche ajoute à celle de F164 le nom du rang (« Reconnu (2 / 8) ») et la devise de la tribu, cliquable.
- **R-1552** Une page « Quêtes » liste les quêtes de la tribu, chacune avec le rang qu'elle demande : d'abord celles de son histoire, puis les quêtes quotidiennes ; dans chaque partie, par rang puis dans l'ordre du jeu. Les quotidiennes n'ont pas d'état : elles ne sont pas suivies. Aucun texte de journal.
- **R-1553** La lecture passe par `GameStateReader` : `QuestManager` (instance, réputations : rang et points), lecture seule, ajoutée à la liste permise pour cette demande. Seuls les sept premiers bits du rang comptent, le dernier est un marqueur du jeu.

## F166 — Classes et métiers

Demande de l'utilisateur du 2026-12-24, reprise le 2026-12-27 : suivre toutes les classes, tous les jobs et tous les métiers, avec leur icône et l'avancement des niveaux ; les niveaux de la classe de base ne comptent plus une fois son job débloqué.

- **R-1560** Onglet « Classes et métiers », suivi : une ligne par classe, job, artisan et récolteur de `ClassJob`, dans l'ordre du jeu, avec son icône.
- **R-1561** Colonnes : type (tank, soigneur, DPS de mêlée, DPS physique ou magique à distance, artisan, récolteur), aussi en filtre ; niveau (« 87 / 100 ») ; expérience vers le niveau suivant, vide au dernier niveau.
- **R-1562** Trois états, comme F164 (R-1541, R-1542) : « Verrouillé », « En cours », « Au maximum ». Une classe est débloquée dès le niveau 1 ; un job l'est quand sa quête est faite, car le jeu lui donne le niveau de sa classe même avant. Le niveau maximal vient de `ParamGrow` ; pour un job restreint, c'est le plus haut niveau de l'équipement que lui seul porte, de ses actions et de ses traits. Une lecture sans aucun niveau est ignorée. La lecture passe par les services de Dalamud, rien d'autre n'est lu en mémoire.
- **R-1563** Une classe dont un job est débloqué reste dans la liste mais ne compte plus dans l'avancement, ni de l'onglet ni global.
- **R-1564** La fiche donne le type, le niveau, l'expérience, la quête qui débloque et le cristal ; la page « Détails », la classe de base ou les jobs, puis les PNJ qui donnent les quêtes, tous cliquables.
- **R-1565** Page « Quêtes » : celles du genre du journal dont plus de la moitié sont réservées à cette classe ou à ce job, par niveau. Aucun texte de journal.
- **R-1566** Page « Tenues » : les tenues que seuls cette classe ou ce job (et la classe ou les jobs liés) peuvent porter en entier, par niveau, avec leur état.
- **R-1567** Page « Actions » : les actions, celles du rôle, puis les traits, chacun avec le niveau qui le donne ; un job a aussi ceux de sa classe qu'il garde. Ce que le personnage a déjà est coloré, quête comprise s'il en faut une. Les sorts du mage bleu restent dans leur onglet.
- **I-1560** Une ligne est au plus dans un état, et une classe et son job débloqué ne comptent jamais tous les deux.

## F167 — Instances

Demande de l'utilisateur du 2026-12-24, reprise le 2026-12-27 : un onglet qui liste tout, sans filtre, et les onglets « Donjons », « Défis » et « Raids » en dessous. Les contenus annexes restent où ils sont.

- **R-1570** Onglet « Instances » : toutes les lignes de « Donjons », « Défis », « Raids » et « Raids en alliance » (R-1740), par extension puis dans l'ordre du jeu, avec leur type, leur détail et leur niveau. Ces onglets passent dessous et se replient comme les autres (R-1261) ; l'emporte sur R-1250, où l'onglet du dessus ne montre pas ce que montrent les siens.
- **R-1571** L'onglet a l'état de ses trois onglets, mais ses lignes ne sont comptées qu'une fois : rien de plus dans l'avancement global, une seule notification, un souhait rangé dans l'onglet d'origine, une fiche qui est celle de l'onglet d'origine. Il a son propre réglage de suivi.
- **I-1570** Une instance est dans « Instances » si et seulement si elle est dans un des trois onglets, et dans un seul.

## F168 — Articles et récompenses des tribus et des commandes spéciales

Demande de l'utilisateur du 2026-12-27, après l'essai de F164 à F166.

- **R-1580** La fiche d'une tribu a une page « Articles », avec une recherche : boutique par boutique, ce que la tribu échange contre sa devise ou vend contre des gils, avec l'état de l'objet s'il est suivi, la condition et le prix. La condition est le rang qu'ouvre la quête demandée par la boutique (la quête d'un rang ouvre le suivant), ou le nom de la quête si elle n'est pas de la tribu. Sans condition connue, la case est vide.
- **R-1581** La page « Quêtes » d'une tribu dit pour chaque quête la réputation gagnée et les récompenses autres que les gils et l'expérience.
- **R-1582** La fiche d'une commande spéciale a une page « Articles », avec une recherche : rang par rang, les objets que le PNJ peut demander, s'ils se fabriquent, se récoltent ou se pêchent, la satisfaction gagnée, et les assignats et gils reçus, de la plus basse à la plus haute collectionnabilité. Les bonus de la semaine ne sont pas comptés.
- **R-1583** La fiche d'un cristal d'âme donne son job, cliquable (réciproque de R-1564).

## F169 — Onglets terminés en vert

Demande de l'utilisateur du 2026-12-27.

- **R-1590** Dans la barre latérale, le nom d'un onglet est en vert quand tout ce qu'il compte est obtenu (le 100 % du récapitulatif : ce qui est exclu ou non suivi ne compte pas). Un onglet replié ne l'est que si ceux qu'il cache le sont aussi. Un onglet vide, non suivi ou dont l'état n'est pas connu garde sa couleur. La couleur suit les changements en une seconde environ.
- **I-1590** Un onglet en vert n'a aucun objet compté qui manque.

## F170 — Monnaie possédée et portraits des tribus

Demande de l'utilisateur du 2026-12-27.

- **R-1600** La fiche d'une tribu dit combien le personnage a de sa devise, devant le nom (« 42x »), zéro compris ; rien sans personnage. Le nombre suit les changements en une seconde environ. C'est une simple lecture (`GetInventoryItemCount`).
- **R-1601** Un objet « L'Art du portrait » dit s'il a déjà été utilisé, partout où l'état d'un objet est montré. L'état vient du jeu et non de l'onglet « Cadres de portrait » : plus de la moitié de ces objets, dont ceux de toutes les tribus, ne donnent qu'un fond et une décoration, sans cadre. Rien quand l'onglet des cadres n'est pas suivi.

## F171 — Les 100 % en couleur

Demande de l'utilisateur du 2026-12-27, dans la suite de F169.

- **R-1610** Dans le récapitulatif, le nom d'un onglet dont tout est obtenu est en vert. Un onglet vide ou dont l'état n'est pas connu garde sa couleur. Contrairement à la barre latérale (R-1590), chaque onglet ne répond que de lui-même.
- **R-1611** Une barre de progression pleine a sa propre couleur, verte par défaut, réglable à côté des autres et montrée par une deuxième barre dans l'aperçu. Elle vaut pour toutes les barres : récapitulatif, onglets et épopée.
- **I-1610** Une ligne n'est terminée que si rien ne lui manque : 1999 sur 2000 ne l'est pas, même arrondi à 100 %.

## F172 — Ce que débloque un « Art du portrait »

Demande de l'utilisateur du 2026-12-27 : ces objets n'étaient pas liés à leur portrait (exemple donné : 46767, Yok Huy).

- **R-1620** Un objet « L'Art du portrait » est lié à ce qu'il débloque par le numéro de son lot (`Item.AdditionalData`, `BannerCondition.UnlockCriteria1` de type 9). Les récompenses de rang du Crystalline Conflict (type 11) ne portent pas ce numéro : le rang est lu dans les noms anglais (« Bronze », « Endless »), puis les saisons d'un même rang se suivent dans le même ordre ; rien n'est lié si leur nombre diffère. L'emporte sur R-1323 pour trouver l'objet d'un cadre. L'objet reste dans son onglet.
- **R-1621** La fiche de l'objet a une ligne « Portrait » qui mène à la fiche du portrait qu'il débloque ; il y en a toujours une.
- **R-1622** La fiche d'un portrait sans cadre montre l'arrière-plan et la décoration l'un sur l'autre. La fiche de l'objet n'a pas d'aperçu (demande de l'utilisateur du 2026-12-27) : le portrait est à un clic.
- **I-1620** Une condition a au plus un objet, et deux rangs n'ont jamais le même.
- **R-1623** L'onglet « Cadres de portrait » devient « Portraits ». Il gardait les seuls cadres ; il a maintenant aussi les portraits qu'un objet débloque et qui n'ont pas de cadre à eux : 28 ensembles (arrière-plan et décoration, dont ceux des tribus) et un décor de carte de personnage. Les lignes déjà là gardent leur numéro, donc leurs souhaits et leurs réglages. Les arrière-plans « standard » des classes, qu'aucun objet ne donne, n'y sont pas.
- **R-1624** Un portrait sans cadre est obtenu quand son objet a été utilisé ; le jeu le dit sans ouvrir l'éditeur de portrait.
- **I-1623** Chaque « Art du portrait » a au moins une ligne dans l'onglet, et deux objets n'ont jamais la même.

## F173 — Tout ce que débloque un « Art du portrait », et son sous-onglet

Demande de l'utilisateur du 2026-12-27 : la fiche ne montrait qu'une chose par objet, alors que 347 objets sur 348 en débloquent plusieurs ; ces objets doivent être rangés sous les portraits.

- **R-1630** La fiche de l'objet liste tout ce qu'il débloque, avec le nom de chaque sorte : cadre, arrière-plan, décoration, puis les éléments de la carte de personnage (fond, décor, bords). Chaque ligne mène à la fiche de l'élément. À partir de 9 lignes, elles défilent. Remplace R-1621.
- **R-1631** La fiche d'un élément a son image dans ses proportions, sa catégorie et l'objet qui le donne. Un élément qui n'est pas une ligne de l'onglet « Portraits » n'est pas compté : il se débloque avec le reste de l'objet.
- **R-1632** Les objets « L'Art du portrait » quittent « Autres objets » pour le sous-onglet « Arts du portrait », sous « Portraits ».
- **R-1633** La fiche de ces objets n'a ni « Recyclage » ni « Éthérolyse » (demande de l'utilisateur).
- **R-1634** Dans le sous-onglet « Arts du portrait », le nom d'un objet est en vert s'il a déjà été utilisé, en rouge sinon ; il garde sa couleur sans personnage, ou quand l'onglet « Portraits » n'est pas suivi.
- **I-1630** Chaque chose qu'un objet débloque a exactement une ligne sur sa fiche, et deux éléments n'ont jamais la même fiche.

## F174 — Les contenus annexes en cartes

Demande de l'utilisateur du 2026-12-27 : de grandes cartes, une par contenu, trois par écran, avec sa progression ; un clic ouvre la fiche comme avant. « Aussi fancy que possible. »

- **R-1640** L'onglet « Contenus annexes » montre six cartes : Eurêka, Bozja, reconstruction d'Ishgard (Azurée et le Diadème), Félicité insulaire, île de Lunule, exploration cosmique. Trois tiennent dans la fenêtre, la liste défile.
- **R-1641** Une carte a une barre pour la progression principale : les quêtes d'histoire, ou les zones débloquées pour Eurêka, qui n'a qu'une quête. Une deuxième barre compte les récompenses obtenues, une seule fois si deux zones donnent la même. S'y ajoutent, selon le contenu, les quêtes annexes, les armes ou outils et les raids. Les quêtes à refaire ne sont pas comptées ; à Bozja, l'ordre du journal sépare l'histoire des armes. Sans personnage, aucun nombre obtenu n'est donné.
- **R-1642** Le fond est l'illustration de la zone débloquée la plus avancée, la première sinon. Chaque zone a sa vignette, sombre si elle est verrouillée, avec dans l'infobulle la quête qui l'ouvre. Un clic sur une vignette ouvre la fiche de la zone, un clic ailleurs celle de la zone du fond, un clic sur la prochaine quête sa chaîne.
- **R-1643** Chaque contenu a sa couleur. Les textes glissent, les images apparaissent et les barres se remplissent à l'ouverture de l'onglet ; la carte et la vignette survolées s'éclairent. Un mouvement s'arrête exactement à sa fin.
- **R-1644** Une quête ou une zone cachée (F92) est « ??? », sans lien ni image. Aucun texte d'histoire.
- **R-1645** Une carte dont tout ce qui est compté est obtenu est verte, comme tout ce qui est obtenu ; le jaune veut dire en cours ou manquant (demande de l'utilisateur du 2026-12-28).
- **R-1646** Les sous-onglets Eurêka, Bozja, île de Lunule et exploration cosmique disparaissent (l'emporte sur R-1250 et R-1366) ; un lien ou une page de démarrage qui y menait mène aux cartes.
- **R-1647** Sur une carte de plusieurs zones, survoler une vignette change le fond pour l'illustration de cette zone, en fondu enchaîné ; il revient ensuite à la zone la plus avancée. Une zone cachée ne change rien (demande de l'utilisateur du 2026-12-27).
- **R-1648** Quand l'histoire est finie, rien ne le dit en plus des barres. Aucune carte, de quelque onglet que ce soit, ne porte « Tout est terminé » : sa couleur le dit déjà (demande de l'utilisateur du 2026-12-28).
- **I-1647** Une image visible n'est jamais remplacée d'un coup par une autre.
- **I-1640** Une quête n'est comptée que dans une ligne d'une seule carte, et chaque zone est dans une seule carte.

Niveaux et rangs : voir F175.

## F175 — Niveaux et rangs des contenus annexes

Suite de F174, acceptée par l'utilisateur le 2026-12-27.

- **R-1650** Le niveau élémentaire (Eurêka), le rang de résistant (Bozja), le rang de félicité (île), le niveau de savoir et les jobs de soutien (île de Lunule) sont lus quand le personnage est dans une zone de ce contenu, le jeu ne les donnant que là. Le dernier vu est gardé pour chaque personnage dans un fichier. Zéro n'est pas une valeur : c'est ce que dit le jeu avant de savoir. Un niveau peut baisser. Simple lecture.
- **R-1651** La carte montre ces valeurs avec leur maximum (60, 25, 20), en vert quand il est atteint. Le maximum du niveau de savoir n'est pas établi : il n'est pas montré. Pour les jobs, le nombre obtenu, et leur niveau dans l'infobulle ; ceux que le personnage n'a pas n'y sont pas nommés. Une valeur jamais vue n'a pas de ligne (demande de l'utilisateur du 2026-12-27). Ces valeurs ne comptent pas pour la carte dorée (R-1645).
- **I-1650** Une lecture sans valeur n'efface jamais ce qui a été vu.

## F176 — Colonnes des tenues

Demande de l'utilisateur du 2026-12-27 : plus de colonnes sur les tenues, dans la fiche et la liste, avec tri, filtre et regroupement.

- **R-1660** La liste des tenues a les colonnes tenue, pièces, source, métier, niveau, niveau d'objet et état. S'y ajoutent, masquées au départ : le détail de la source, l'extension, la version, la rareté, le sexe et les propriétés oui/non. Toutes sauf le nom se choisissent dans les réglages de l'onglet, comme ailleurs (F90).
- **R-1661** Le niveau et le niveau d'objet d'une tenue sont les plus hauts de ses pièces ; son métier est celui de la plupart. Elle est rangeable au bahut, échangeable, vendable au marché ou de haute qualité si toutes ses pièces le sont ; elle est teintable dès qu'une pièce l'est, car les accessoires ne le sont presque jamais.
- **R-1662** Le métier, le niveau, le niveau d'objet, la rareté et le sexe filtrent et regroupent les tenues ; les propriétés oui/non filtrent ; la source regroupe (elle a déjà son filtre). Un filtre sans choix qui distingue les tenues n'est pas proposé.
- **R-1663** Chaque colonne trie, par son titre ou par la fenêtre des filtres, affichée ou non ; ce qui n'a pas de valeur reste en dernier. Le tri enregistré auparavant est conservé. La colonne que le regroupement répète n'est pas montrée.
- **R-1664** Dans la fiche, le tableau des pièces donne aussi leur niveau, leur niveau d'objet et leur nombre de teintures. Une colonne sans aucune valeur n'est pas montrée.
- **I-1660** Trier n'ajoute ni ne retire aucune tenue.

## F177 — Descriptions partout (à l'essai)

Demande de l'utilisateur du 2026-12-27, sur une branche à part, pour juger du résultat ; il craint surtout pour les poissons.

- **R-1670** La fiche d'un objet, d'un poisson, d'une recette, d'un projet d'atelier ou d'une ALEA montre la description du jeu, sous les champs d'en-tête, avec son titre (R-1339). Une fiche de collection sans texte à elle montre celle de l'objet qui la débloque. Rien n'est montré quand le jeu n'a pas de texte : c'est le cas des tenues. Les quêtes et les objets de quête n'en ont jamais, pour ne rien révéler.
- **R-1671** Une description a au plus trois lignes en vue pour un poisson, quatre pour un objet, une recette ou un projet, six ailleurs ; le reste défile. Le réglage qui masque les descriptions (R-1344) vaut pour toutes.
- **R-1672** La description vient après les champs d'en-tête : chiffres, métier, niveau, lieu, obtention. Pour une recette et une ALEA, dont les chiffres étaient en tête de la liste, ils sont maintenant au-dessus d'elle (demande de l'utilisateur du 2026-12-27).
- **R-1673** Pour un poisson, l'ordre est : appât et technique, description, conditions, poissons à prendre avant, lieux.

## F178 — Vignette des atmas

Demande de l'utilisateur du 2026-12-27. Remplace R-429 et R-430 : la vignette est de nouveau proposée, refaite d'après celle du jeu.

L'élément du jeu est `_TextRelicAtma` (`ui/uld/TextRelicAtma.uld`). Aucune fonction connue ne permet de l'afficher : le plugin le reproduit, sans rien appeler dans le jeu.

- **R-1680** Le mode « Vignette d'objet » (à l'écran, comme les atmas) se choisit pour chaque type de notification, entre le bandeau et Dalamud. Une vignette enregistrée autrefois est de nouveau utilisée.
- **R-1681** Elle a les images, les places, les tailles et les polices du fichier du jeu : cartouche beige arrondi, titre en majuscules, case de l'objet, nom. Le titre est « Nouveau : <onglet> » ou « Ensemble complété ». Sans icône, le nom prend la place de la case. Un titre en japonais prend la police ordinaire, l'autre n'ayant pas ces caractères.
- **R-1682** Son animation est celle du fichier, à 30 images par seconde : deux cartouches arrivent d'en haut et d'en bas, un éclat, puis le texte ; 3,7 secondes en tout. Elle est centrée, aux sept dixièmes de la hauteur de l'écran (la place exacte dans le jeu n'est pas établie).
- **R-1683** Les vignettes se suivent, une à la fois. Au-delà de cinq en attente, la dernière dit combien il y en a de plus.
- **R-1684** Le son choisi pour la notification accompagne sa vignette, un dixième de seconde après son arrivée (demande de l'utilisateur du 2026-12-27) ; une vignette qui attend n'est pas encore entendue.
- **R-1685** Un réglage place la vignette au centre, comme les atmas, ou à l'emplacement que le joueur a donné aux notifications du jeu (`_Notification`), centrée dessus et ramenée dans l'écran. Cet emplacement est seulement lu ; s'il est inconnu, la vignette est au centre.
- **R-1686** La case montre l'infobulle de l'objet qui débloque l'élément, ou celle de la tenue. Sans objet, il n'y en a pas.
- **I-1680** À chaque instant, l'opacité et les teintes restent entre 0 et 1, et rien n'est visible au début ni à la fin.
- **I-1681** Aucune notification n'est oubliée : elle a sa vignette ou elle est comptée dans la dernière.

## F179 — Fiche par la commande

Demande de l'utilisateur du 2026-12-27.

- **R-1690** `/zenith <numéro>` ouvre la fiche de l'objet, de la tenue ou de la quête qui a ce numéro, celui que la fiche affiche (R-1381). La fenêtre principale n'est ni ouverte ni changée de page. Les objets passent avant les quêtes ; les numéros des deux ne se recouvrent pas.
- **R-1691** Un numéro inconnu, ou celui d'une quête cachée par les réglages, le dit dans le chat du joueur, sans rien ouvrir. Tout autre texte ouvre la fenêtre, comme avant (R-451).
- **R-1692** Une fiche seule s'ouvre au milieu de l'écran, ou à la place de la fiche qu'elle remplace ; à côté de la fenêtre principale quand celle-ci est ouverte.

## F180 — Fiche par le clic droit du jeu

Demande de l'utilisateur du 2026-12-27.

- **R-1700** Le menu qu'ouvre le jeu au clic droit sur un objet a une entrée de plus, « Ouvrir la fiche », marquée d'un Z. Elle ouvre la seule fiche, comme R-1690. Une seule classe (`GameItemMenu`) touche à ces menus, et n'y fait qu'ajouter cette entrée ; rien n'est envoyé.
- **R-1701** L'objet est celui de l'inventaire cliqué ; dans le chat, le journal d'artisanat, les listes de matériaux et le carnet de récolte, celui que la fenêtre du jeu désigne ; ailleurs, celui qui est sous la souris. Sa qualité ne compte pas. Un objet de quête, un joueur ou un objet inconnu n'a pas l'entrée. Simples lectures.

## F181 — Essayer toute une tenue

Demande de l'utilisateur du 2026-12-27.

- **R-1710** Le menu d'une tenue, dans la liste comme dans sa fiche, a l'entrée « Essayer toute la tenue » : ses pièces vont une à une, dans l'ordre des emplacements, dans la fenêtre d'essayage du jeu, par la même fonction que pour une seule pièce. Une autre tenue demandée entre-temps prend sa place.
- **R-1711** (revue le 2026-12-29, demande de l'utilisateur) Cette fenêtre ne garde les pièces ensemble que si son option « Mémoriser/Effacer les données d'essayage » est active. Le plugin l'active le temps d'essayer chaque pièce après la première, puis remet aussitôt le choix du joueur, dans le même appel. La première pièce acceptée remplace donc ce qui était essayé, sauf si le joueur avait lui-même activé l'option. C'est le seul champ du jeu qu'écrit `Zenith.Ui.Native.ItemMenu` (exception à R-95) : une marque en mémoire, comme celle que pose la case du jeu, qui n'appelle rien quand on l'active. Mesuré en jeu par l'utilisateur le 2026-12-29 avec le moniteur réseau de Dalamud : aucun trafic remarqué pendant l'essayage d'une tenue.

## F182 — Les raids en cartes, par série

Demande de l'utilisateur du 2026-12-27 : une interface sur mesure pour les raids et les raids en alliance, dans la fenêtre principale, sans passer par une fiche ; un filtre global normal / sadique.

- **R-1720** L'onglet « Raids » montre une grande carte par série : pour chaque extension, celle à huit joueurs puis celle en alliance. Deux tiennent dans la fenêtre. Une carte a le nom que le journal donne à la série, une barre par difficulté, une pour le butin, et l'illustration de chaque combat, par palier ; un carré dit l'état de chaque version. Le fond est l'illustration du dernier combat terminé, sinon du premier ; survoler une vignette le change (comme R-1647). Mêmes mouvements que R-1643, une couleur par série, verte quand tout est terminé.
- **R-1721** Le nom d'un palier et celui de ses combats viennent des noms du jeu, dans toutes les langues.
- **R-1722** Le butin compté est ce qui se collectionne et que le mod suit (mascottes, montures, cartes, rouleaux…), une fois par série ; l'équipement n'est pas compté.
- **R-1723** « Tous », « Normal » ou « Sadique » vaut pour toutes les cartes et toutes les pages de série, et il est retenu. Ce qu'un mode ne montre pas n'est pas compté ; une série sans rien à montrer n'a pas de carte. Un raid en alliance est normal.
- **R-1724** Un clic sur une vignette ouvre la série à son palier, un clic ailleurs sur la carte au premier palier non terminé. La page de la série remplace les cartes, avec un onglet par palier et un bouton de retour ; choisir de nouveau « Raids » dans la barre latérale revient aussi aux cartes.
- **R-1725** Un combat y a son illustration, l'état de chaque version et son butin : ce qui se collectionne d'abord, puis coffres et matériaux, puis l'équipement. Ce qui manque a un cadre doré, ce qui est obtenu un cadre vert et une image atténuée. Un clic sur un objet ouvre sa fiche, un clic sur le combat celle du raid. Ce qui ne tient pas est compté, avec un lien vers la fiche.
- **R-1726** Un lien vers un raid ouvre sa série ; un raid qui n'est dans aucune (Bozja, chaotiques) est montré dans la liste, sans changer l'affichage choisi.
- **R-1727** Un bouton passe des cartes à la liste et inversement ; le choix est retenu. Les cartes sont l'affichage d'origine.
- **I-1720** Un raid est dans une seule série, une seule fois ; toute version sadique est avec sa version normale.
- **I-1721** Un combat caché (F92) est « ??? », sans image, sans lien ni butin.

## F183 — Les tribus et les commandes spéciales en cartes

Suite de F182, sur le même modèle (accord de l'utilisateur du 2026-12-27). R-1723 mis à part, les règles communes des cartes valent ici : page dans la fenêtre principale, retour (R-1724), cadres des objets (R-1725), liens (R-1726), bouton vers la liste (R-1727).

- **R-1730** Trois cartes tiennent dans la fenêtre. Celle d'une tribu montre son rang, son histoire, les articles qui se collectionnent, la monnaie possédée, et l'illustration de chaque quête de son histoire ; le fond est celle de la dernière quête terminée, sinon de la première, ou celle que la souris survole. Un clic sur une illustration ouvre l'enchaînement de la quête. Une couleur par extension, verte quand le dernier rang est atteint et que tout ce qui est compté l'est aussi.
- **R-1731** La première barre porte le nom du rang et compte les points vers le suivant ; au dernier rang, ou avant le premier, elle compte les rangs.
- **R-1732** Un clic sur la carte ouvre la page : la carte en haut, puis une ligne par rang (atteint en vert, en cours en jaune) avec les points à gagner et ce qu'il apporte : les articles vendus pour une tribu, les objets demandés puis les récompenses du rang pour un client. Ce qui demande autre chose qu'un rang est dans une dernière ligne.
- **R-1733** La carte d'un client a son portrait, ses livraisons de la semaine, et ce qu'il demande au rang actuel (au premier avant de le connaître), par type.
- **R-1734** Au-dessus des clients, le total des livraisons de la semaine, sur douze.
- **I-1730** Une tribu cachée (F92) est « ??? » : ni image, ni monnaie, ni page. Une quête cachée est « ??? », sans image ni lien.
- **I-1731** Un article n'est que dans une ligne, sauf s'il est vendu à plusieurs rangs.

## F184 — Les raids en alliance à part, et le filtre des tribus et des commandes spéciales

Demande de l'utilisateur du 2026-12-28.

- **R-1740** « Raids en alliance » est un onglet à lui, sous « Instances » après « Raids » : les raids en alliance et les raids chaotiques, que le jeu nomme aussi raids en alliance. « Raids » garde les autres. Chacun a ses cartes, sa liste, son suivi, ses filtres et ses notifications ; l'emporte sur R-1720, où les deux séries d'une extension se suivent.
- **R-1741** À la première ouverture, le nouvel onglet reprend les choix faits pour « Raids » : suivi, notification, colonnes, cartes ou liste. Les souhaits de raids en alliance y passent.
- **R-1742** La page d'une série qui n'a qu'un palier n'a pas de barre d'onglets : ses combats prennent la place. L'onglet des raids en alliance n'a pas le choix normal / sadique (R-1723), qui n'y change rien.
- **R-1743** Au-dessus des tribus et des clients : « Tous », « En cours » (tout ce qui n'est pas terminé), « Terminées », retenu pour chacun des deux onglets. Terminée a le sens de la carte verte (R-1730). Le filtre n'apparaît pas tant que rien n'est connu, et tout est alors montré ; le total de la semaine (R-1734) compte toujours tous les clients.

## F185 — Les donjons et les défis en cartes

- **R-1750** « Donjons » et « Défis » s'ouvrent en cartes, une par extension, comme les raids (R-1720) ; la liste reste disponible. La page d'une extension a un onglet par type. La carte compte les combats faits par type, puis le butin ; ce qui n'a pas de fin (R-571) est montré sans être compté.
- **R-1751** La carte montre les images de tous les types à la suite, aussi grandes que la place le permet, 40 au plus. Les exercices des novices et ce qui n'a pas d'image n'y sont pas dessinés : ils restent dans les nombres et sur la page.
- **R-1752** Au-dessus des cartes : « Tous », « À faire », « Terminés », retenu pour chacun des deux onglets. Les nombres et le pourcentage restent ceux de toute l'extension. Ce qui n'est pas compté n'est ni à faire ni terminé.

## F186 — Souhaiter depuis une fiche, et lignes de déblocage

- **R-1760** Une étoile à droite du nom, dans la fenêtre de détail, met ou retire le souhait de ce que montre la fiche, avec les règles des listes : absente sans personnage, pour un onglet non suivi ou sans état, et pour ce qui est obtenu, sauf si c'est déjà souhaité. Pour une tenue, elle vaut pour toutes les pièces manquantes (R-303).
- **R-1761** Les lignes « Débloque » des utilisations d'un objet (R-727) mènent à la fiche de ce qu'il débloque, et y sont toutes. Une liste masquée d'une fiche est mise hors de la fenêtre (R-870), pour ne pas recevoir les clics à la place d'une autre.

## F187 — Recommandations : les souhaits à acheter

- **R-1770** Nouvelle rubrique « Souhaits à acheter maintenant » : chaque souhait non obtenu dont l'objet est vendu contre une monnaie, des objets, des sceaux de Grande Compagnie ou des gils, quand le personnage a de quoi payer tout le prix. La ligne dit le vendeur, la zone, le prix et ce que l'objet débloque. Une ligne par objet ; chaque souhait est évalué seul, même si deux se paient avec la même monnaie.
- **R-1771** Rien n'est dit si l'objet est déjà possédé (sacs, arsenal, sacoches, servants), si une quête ou un haut fait demandé par la boutique manque (donc le rang d'une tribu), si le rang dans la Grande Compagnie ne suffit pas, ou si le vendeur est inconnu, sauf pour la monnaie d'une tribu.
- **R-1772** Mis à jour quand les souhaits, l'inventaire ou les monnaies changent. L'emporte sur R-403 et sur R-400 pour ces objets.

## F188 — Les donjons à embranchements et les donjons sans fond à part

- **R-1780** Deux nouveaux onglets sous « Instances », après « Donjons » : « Donjons à embranchements » et « Donjons sans fond ». « Donjons » garde les autres : donjons, chasses au trésor, exercices des novices. L'emporte sur R-570 pour l'onglet de ces lignes.
- **R-1781** Ils s'ouvrent en cartes, une par donjon. Un donjon à embranchements montre ses voies trouvées et ses difficultés terminées ; un donjon sans fond, le plus haut étage prouvé par les hauts faits (R-574). Puis le butin de collection, 36 objets au plus, ce qui manque d'abord. Ce qui n'est pas lisible n'est pas dit. Un clic ouvre la fiche du donjon.
- **R-1782** À la première ouverture, les deux onglets reprennent les choix faits pour « Donjons » : suivi, notification, colonnes, cartes ou liste. Les souhaits y passent.
- **R-1783** Un donjon sans fond n'a toujours pas de fin (R-571) : son onglet ne montre que le nombre de lignes et n'est pas dans le récapitulatif.
- **R-1784** Le filtre « À faire » / « Terminés » (R-1752) vaut pour ces cartes : terminé quand toutes les étapes le sont, donc au dernier étage pour un donjon sans fond. Le butin ne compte pas.

## F189 — Souhaiter tout ce qui manque, par type

- **R-1790** Un bouton « + » dans la barre des cartes et des listes ouvre un menu : une action par type (montures, mascottes, cartes, tenues, etc.) avec le nombre d'éléments, et « Tout » s'il y a plusieurs types. Il porte sur ce que la page montre : les cartes ou les lignes qui passent les filtres et la recherche, ou la série, le palier ou la tribu ouverte.
- **R-1791** L'action ajoute ce qui n'est pas encore souhaité. Si tout l'est déjà, elle retire tout, y compris ce qui avait été souhaité un par un.
- **R-1792** Onglets concernés : instances, tribus, commandes spéciales, ALEA, événements et quêtes, par ce qu'ils donnent ; les collections, par leurs propres lignes. Une tribu ou un client compte pour ses articles et ses récompenses de rang.
- **R-1793** Seulement ce qui manque : ni l'obtenu, ni ce que les réglages excluent, ni un onglet non suivi ou jamais lu, ni ce qui est masqué. Le contenu d'un coffre compte. Une pièce de tenue est souhaitée comme pièce (R-303).

## F190 — Les quêtes quotidiennes des tribus ne sont pas suivies

- **R-1800** Les quêtes répétables des tribus ne sont plus dans l'onglet « Quêtes » : ni ligne, ni état, ni filtre. L'emporte sur R-560. Seule la page « Quêtes » de leur tribu les liste (R-1552), et leur fiche s'ouvre toujours. Leurs quêtes d'histoire restent dans l'onglet, comme les autres quêtes répétables du jeu. L'anti-divulgâchage continue de s'appliquer à elles.

## F191 — Les choix dans l'histoire d'une tribu

- **R-1810** Des quêtes d'histoire qui s'excluent l'une l'autre (les trois stèles des Qitari) comptent pour une seule sur la carte. Avant le choix, les illustrations des deux versions sont montrées ; ensuite, seulement celle qui est faite.

## F192 — Les événements en cartes

- **R-1820** L'onglet « Événements » s'ouvre en cartes, une par événement, dans l'ordre de la liste ; un bouton revient à la liste (R-1727). La carte montre l'édition en cours, sinon la prochaine, sinon la dernière : ses dates (en vert si elle a lieu, en jaune si elle est à venir) et l'illustration de sa dernière quête, sinon celle de l'édition la plus récente qui en a une. Les barres : récompenses de cette édition, de toutes s'il y en a plusieurs, quêtes de l'édition. Puis les récompenses de cette édition seulement (demande de l'utilisateur du 2026-12-28), 36 au plus, ce qui manque d'abord ; « +n » compte le reste et ce qui n'est pas un objet. Un clic ouvre la fiche de l'événement, sur cette édition.
- **R-1821** Quatre filtres : « Tous » ; « En cours », les événements qui ont lieu, les permanents compris ; « À faire », ceux qui ont lieu et dont une récompense de cette édition manque ; « Terminés », ceux dont toutes les récompenses connues, de toutes les éditions, sont obtenues, même passés. Les quêtes ne comptent pas. Sans récompense connue, un événement n'est ni « À faire » ni « Terminé ».
- **R-1822** Une récompense manquante dont tous les événements sont finis a une case rouge et une image rougie, après celles qu'on peut encore obtenir. Elle reste dorée si une autre source existe (un défi, un haut fait), sauf la boutique en ligne, ou si la fin de l'événement n'est pas connue.
- **R-1823** Une carte n'a que la hauteur de ce qu'elle montre, trois des plus hautes tenant dans la fenêtre. Un événement commencé et sans date de fin n'a pas de dates, seulement son état (« Permanent », « En cours »).

## F193 — Les classes et métiers en cartes

- **R-1830** L'onglet « Classes et métiers » s'ouvre en cartes, une par classe, job, artisan ou récolteur, sans les classes dont le job est débloqué (R-1563). La carte donne le rôle, le niveau, l'expérience du niveau en cours, les quêtes de R-1565 (chacune une fois, sans celles qu'un choix a rendues impossibles) et les tenues de R-1566, celles qui manquent d'abord, 36 au plus. Le fond est l'illustration de la dernière quête terminée, sinon de la première. Tant que le job est verrouillé, la quête qui le débloque est nommée. Hauteurs de R-1823. Un clic ouvre la fiche.
- **R-1831** « Terminé » : au dernier niveau et toutes ses quêtes faites ; les tenues ne comptent pas. Filtres « Tous », « En cours » (tout ce qui n'est pas terminé), « Terminés » ; tout est montré tant que les niveaux ne sont pas connus.

## F194 — Les cartes compactes des donjons à embranchements et sans fond

- **R-1840** Les cartes de R-1781 ont la hauteur de ce qu'elles montrent, comme celles des événements (R-1823) : un donjon sans butin connu tient sur une petite carte. Au-delà de 36 objets, la carte dit combien d'autres il y a. Le reste de R-1781 et de R-1784 ne change pas.

## F195 — Ce qu'achètent les monnaies des donjons à embranchements et sans fond

Demande de l'utilisateur du 2026-12-28 : plus d'informations sur ces cartes.

- **R-1850** Les récompenses d'un donjon à embranchements ou sans fond comprennent ce que ses monnaies achètent, lu dans les boutiques du jeu. Aucune feuille ne relie une monnaie à son donjon : la correspondance est dans le plugin (`DungeonRewards`), et un donjon plus récent n'a que son butin. Les versions du donjon partagent sa carte, donc leurs monnaies aussi. La carte montre ce qui se collectionne, et une tenue quand toutes ses pièces s'achètent ; son compteur s'appelle « Récompenses ». Complète R-1781.
- **R-1851** La fiche du donjon a une partie « Articles », même quand elle est seule, avec tout ce que ces monnaies achètent. Le bouton « + » (F189) prend aussi ces objets. L'origine d'un objet reste « Échange » : le donjon ne le donne pas lui-même.
- **R-1852** Les récompenses comprennent aussi ce que contiennent les sacs à faire expertiser d'un donjon sans fond, et ce que les textes de la communauté disent trouvé dans le donjon (un haut fait ou un prix ne compte pas). La fiche liste les sacs, dont le contenu s'ouvre d'un clic, sans répéter leurs objets à côté. Sur la carte, ce qui manque vient d'abord, puis les collections qui ont le moins d'objets : une monture ou une ombrelle passe avant les rouleaux d'orchestrion.
- **R-1853** Un clic sur une tenue dans une carte (donjons, événements, classes et métiers) ouvre la fiche de la tenue (F156), avec ses pièces, et non celle de l'objet.

## F196 — Le bestiaire en cartes

- **R-1860** L'onglet « Bestiaire » (F149) s'ouvre en cartes, une par classe et par grande compagnie. La carte donne le rang à chasser, les pages faites de ce rang puis de tout le carnet, les monstres de ce rang qui restent (au survol : tués sur demandés et lieu ; un clic ouvre la fiche du monstre) et, en bas, leurs zones. Le fond est celui de la classe (R-1830). Un clic sur la carte ouvre la première page qui n'est pas faite. Hauteurs de R-1823.
- **R-1861** Filtres « Tous », « En cours » (tout ce qui n'est pas terminé), « Terminés ». Les carnets des compagnies où le personnage n'est pas ne sont jamais « En cours ». Tout est montré tant que rien n'est connu.

## F197 — Les vents éthérés en cartes

- **R-1870** L'onglet « Vents éthérés » (F147) s'ouvre en cartes, une par zone, dans l'ordre de la liste. La carte donne l'extension, la région, les vents de terrain puis ceux des quêtes, et une icône par vent, ceux qui manquent d'abord. Au survol : le nom et les coordonnées. Un clic sur un vent de terrain ouvre la carte du jeu à cet endroit ; sur celui d'une quête, la quête. Une quête masquée n'a ni nom, ni lieu, ni clic. Un clic sur la carte ouvre la fiche de la zone.
- **R-1871** Filtres « Tous », « En cours » (tout ce qui n'est pas terminé), « Terminés » ; tout est montré tant que rien n'est connu.
- **R-1872** Les zones d'A Realm Reborn n'ont pas de vents : le jeu y déclare, pour Mor Dhona, la quête qui débloque le vol ; elle n'est ni en carte ni en liste, et ne compte pas (corrige R-1405). Ces cartes ont toutes la même hauteur, choisie pour que des cartes entières remplissent la fenêtre.
- **R-1873** Le fond de ces cartes est l'écran de chargement de la zone (`TerritoryType.LoadingImage`, demande de l'utilisateur du 2026-12-28), recadré sans ses bords noirs. Le jeu donne le même à plusieurs zones voisines de Heavensward et de Stormblood. Une zone masquée n'en a pas.

## F198 — Le carnet d'exploration en cartes

- **R-1880** L'onglet « Carnet d'exploration » s'ouvre en cartes, une par lieu, par extension puis dans l'ordre du jeu ; les quartiers d'une même ville font une seule carte. La carte donne l'extension, la région, les points de vue vus et une icône par point. Au survol : le nom, l'emote et les heures. Un clic sur une icône ouvre la fiche du point. Le fond est l'écran de chargement de la zone (R-1873), les hauteurs celles de R-1872. Un point masqué n'a ni nom, ni image, ni clic ; la carte est masquée quand tous le sont.
- **R-1881** En bas de la carte : combien de points manquants ont des heures imposées et sont à la bonne heure ; ils viennent en premier. Rien pour les points sans horaire. La météo n'est pas prise en compte. Relu à chaque heure d'Éorzéa.
- **R-1882** Filtres « Tous », « En cours » (tout ce qui n'est pas terminé), « Terminés » ; tout est montré tant que rien n'est connu.
- **R-1883** Une seconde barre, « Expérience » précédée du symbole du jeu : l'expérience des points vus, sur celle de tous les points du lieu ; elle ne compte pas dans le pourcentage de la carte. Par point : 0,75 × `ScaledQuestXP` × `QuestExpModifier` de `ParamGrow` au niveau minimal du point ; ce rapport n'est pas dans les fichiers du jeu, il redonne exactement les montants relevés par la communauté (8 775, 18 750, 40 500, 84 150, 186 480). Pas de barre pour A Realm Reborn, dont les points n'ont pas de niveau, ni pour une carte masquée.

## F199 — Corrections de la relecture des cartes

- **R-1890** Sur la page d'une série, d'un groupe de donjons ou de défis, chaque onglet ouvre toujours son propre palier, même après être passé par une autre extension dont les onglets ont les mêmes noms.
- **R-1891** Tant que le jeu n'a jamais donné la liste des hauts faits au personnage, l'étage atteint dans un donjon sans fond est inconnu : ni barre ni pourcentage, « ? » dans la liste, et la carte reste visible quel que soit le filtre (précise R-1781, R-1784).
- **R-1892** Un lien vers un raid, un défi ou un donjon que le filtre ou le mode en cours laisse de côté l'ouvre dans la liste, sans changer ce filtre (complète R-1726).
- **R-1893** « Souhaits à acheter maintenant » : le rang d'ALEA partagés n'est pas lisible. Un objet payé en gemmes bicolores n'y figure que s'il est vendu dès le premier rang, dans la première boutique d'un marchand qui en a plusieurs (`FateShop`) ; les autres sont laissés de côté (complète R-1771).
- **R-1894** Changer ce que les réglages excluent met les cartes à jour aussitôt.

## F200 — Les voies des donjons à embranchements

- **R-1900** La fiche d'un donjon à embranchements a une page « Voies », après celles du butin : chaque voie avec l'icône et le titre du journal d'exploration, « Trouvée » ou « À trouver », puis chaque difficulté, terminée ou non, avec leur nombre. Aucun état tant que rien n'est lisible ou que l'onglet n'est pas suivi.
- **R-1901** Un clic sur une voie trouvée ouvre son récit et son illustration, tels que le jeu les donne dans le journal. Une voie non trouvée garde son titre (déjà donné par R-573) mais n'a ni récit, ni image, ni clic. Le jeu ne dit nulle part comment trouver une voie : rien n'est inventé à ce sujet.
- **R-1902** Sur la fiche d'un donjon à embranchements ou d'un donjon sans fond, la catégorie de butin « Ailleurs » s'appelle « Récompenses » (demande de l'utilisateur du 2026-12-28) ; les autres instances gardent leurs libellés.

## F201 — Une première ouverture sans saccade

- **R-1910** Trois secondes après la connexion d'un personnage, ce dont la première ouverture a besoin est calculé d'avance, une étape par image : chaque onglet, puis le récapitulatif, les recommandations et l'épopée. Recommencé pour un autre personnage. Rien n'est affiché ni envoyé.
- **R-1911** Le code des fenêtres est compilé d'avance, sur un fil à part de la plus basse priorité, sans être exécuté ; ce travail s'arrête si le plugin est déchargé. Ce qui ne peut pas l'être l'est à l'usage, comme avant.
- **R-1912** La recherche de nouveautés (R-424) s'arrête après 3 ms et reprend à l'image suivante, au lieu de relire tous les onglets d'un coup ; un onglet commencé est toujours fini.

## F202 — Navigation : rail d'icônes et onglets par famille

L'emporte sur R-724, R-1250, R-1261, R-1365 et R-1366 pour la fenêtre native.

- **R-1920** La colonne de gauche est un rail d'icônes du jeu (types de missions et styles de jeu, qui ont la même bordure), sans texte : le nom est dans l'infobulle. En haut les pages (récapitulatif, épopée, souhaits, recommandations) selon R-923 et R-944 ; l'infobulle des deux dernières dit aussi leur nombre, jamais l'icône. Dessous, un peu à l'écart, huit familles : équipement, collections, instances, aventure, exploration, métiers, mobilier, objets. Tout onglet est dans une seule famille. Un halo entoure l'entrée de la page affichée, plus léger sous la souris.
- **R-1921** Les onglets de la famille affichée sont au-dessus de la page. Cliquer sur une famille ouvre l'onglet qu'on y a vu en dernier depuis le chargement, sinon le premier. Un lien vers un onglet affiche sa famille. Les pages du haut et les paramètres n'ont pas d'onglets.
- **R-1922** Ce sont les onglets du jeu. Ils passent à la ligne quand la place manque, répartis également, et chaque ligne occupe toute la largeur ; aucun n'est caché. La page prend la hauteur qui reste.
- **R-1923** L'ordre choisi (R-520) vaut à l'intérieur de chaque famille, réglages et récapitulatif compris ; un ordre enregistré avant reste valable.
- **R-1924** « 100 % » est écrit en vert, sur un fond sombre, au coin de l'icône d'une famille quand tous ses onglets suivis sont complets, selon les règles de R-1590.
- **R-1925** Les sous-onglets de R-1250 ne sont pas au niveau des autres : ils sont sur une ligne à part, plus petits, sous leur onglet, celui-ci en premier, et seulement quand l'un d'eux est affiché. Leur onglet reste alors choisi sur la première ligne ; il n'est en vert que si tous le sont. Une famille faite d'un seul groupe (instances, mobilier) les a sur la première ligne. Un groupe reste entier quel que soit l'ordre choisi ; les réglages ne déplacent que les onglets de la première ligne.

## F203 — Le butin à l'entrée d'une instance

- **R-1930** À l'entrée d'une instance dont le butin est connu, une fenêtre du jeu le montre, une fois le chargement fini et les possessions lues. Elle se ferme à la sortie. Fermée par le joueur, elle ne revient pas avant une autre entrée. Un palier de donjon sans fond ou une version d'un donjon à embranchements montre le butin du donjon entier (R-683). L'instance en cours est seulement lue.
- **R-1931** Tout est sur une seule page défilante, en sections : « À collectionner » d'abord (ce que le mod suit hors équipement, contenu des sacs compris), puis le reste par boss, coffres, fin d'instance ou monnaies. Un objet à collectionner n'est que dans la première. Un boss est désigné par son nom (demande de l'utilisateur du 2026-12-28), par son numéro si le jeu n'en donne pas ; le nom a toute la largeur que le compteur laisse, entier dans l'infobulle s'il est long. L'objet est une icône : infobulle du jeu, clic pour sa fiche, étoile s'il est souhaité. Ce qui est masqué (F92) ou laissé de côté (R-1425) n'y est pas. La hauteur suit le contenu, jusqu'à une limite ; le reste défile.
- **R-1932** Ce qui est possédé a un cadre vert et une image atténuée, ce qui manque un cadre doré, ce qui n'est pas suivi un cadre gris ; dans chaque section, ce qui manque vient d'abord et le titre dit « obtenus / suivis ». Un équipement est possédé où qu'il soit : sacs, arsenal, sacoche, servants, commode, armoire. La case « Masquer ce que je possède » le retire, sans changer les nombres ; elle est gardée d'une session à l'autre.
- **R-1933** Réglage *Général* : ouvrir s'il manque un objet à collectionner (par défaut), toujours, ou jamais. Un état illisible compte comme manquant. Un butin inconnu n'ouvre rien.
- **R-1934** La fenêtre est toujours contre le bord gauche ou droit de l'écran, à gauche au départ. Lâchée ailleurs, elle rejoint le bord le plus proche à la même hauteur ; le bord et la hauteur sont gardés.

## F204 — Des cartes condensées, d'une seule hauteur

Demande de l'utilisateur du 2026-12-28. L'emporte sur R-1640, R-1730, R-1823, R-1840, R-1872 et R-1880 pour la hauteur des cartes.

- **R-1940** Dans les onglets Contenus annexes, Tribus, Livraisons, Événements, Classes et métiers, Bestiaire, Vents éthérés, Carnet d'exploration, Donjons à embranchements et Donjons sans fond, toutes les cartes d'une page ont la même hauteur, quel que soit leur contenu. Elle est choisie pour que des cartes entières remplissent la fenêtre : quatre, trois si les onglets prennent deux lignes. La fenêtre ne change pas de taille.
- **R-1941** Le libellé et le nombre d'une barre sont écrits dans la barre. Trois barres et la dernière ligne ne se recouvrent jamais.
- **R-1942** Trois lignes d'icônes au plus, centrées en hauteur. Ce qui n'a pas de place est compté (« +5 ») dans la place qui suit la dernière icône.
- **R-1943** Les images des zones d'un contenu annexe sont sur deux lignes, celles des quêtes d'une tribu sur trois au plus.
- **R-1944** Les quatre combats d'un palier de raid tiennent sans défiler ; les rangs d'une tribu remplissent aussi la place par lignes entières. Les cartes des raids, donjons et défis, dont les images demandent de la place, restent à deux par fenêtre.

## F205 — Le butin des opérations sur le terrain

- **R-1950** La fenêtre de butin (F203) s'ouvre aussi à l'arrivée dans une zone d'Eurêka, de Bozja ou de l'île de Lunule, selon le même réglage (R-1933), et se ferme à la sortie. La zone est reconnue par son territoire. Les camps (Gangos, village d'accueil) n'ouvrent rien.
- **R-1951** « À collectionner » réunit ce que les collections disent de la zone (R-1184), tenues comprises, et ce qui se collectionne dans ses raids, ses ALÉAs et ses coffres ; chaque récompense une fois. Une ligne sans objet a son icône, son nom dans l'infobulle et sa fiche. Suivent les autres objets : par raid de la zone, puis ALÉAs, puis coffres par sorte, puis ce qui n'est pas suivi. Les articles des marchands qui ne se collectionnent pas n'y sont pas. Mêmes règles d'anti-spoil et d'exclusion que les instances.

## F206 — Ce qui manque, en rouge dans les boutiques du jeu

Demande de l'utilisateur du 2026-12-28 : les fenêtres du jeu, et seulement ce qui se collectionne.

- **R-1960** Chez les vendeurs et échangeurs du jeu, le nom d'un objet est en rouge s'il se collectionne, s'il manque et s'il n'est rangé nulle part (sacs, arsenal, sacoche, servants, commode, armoire). Une pièce d'équipement ne l'est que si elle manque à une tenue suivie. Ce qui n'est pas suivi, est laissé de côté (R-1425) ou n'est pas lu garde sa couleur. L'objet est reconnu à son nom, même coupé ou sur deux lignes ; dans le doute, rien n'est rouge.
- **R-1961** Réglages *Général* (R-2030). Désactivés, les noms du jeu reviennent aussitôt, comme à l'arrêt du mod.
- **R-1962** Exception à R-94 et R-95, confinée à `Zenith.Game.ShopTint` : elle n'écrit que les symboles de R-1990 devant les noms de ces fenêtres, sur l'écran du joueur. Elle ne clique, n'achète et n'envoie rien. Les tests de sécurité n'autorisent que l'écriture d'un texte, et dans cette seule classe.

## F207 — Les ensembles du Dreamfitting, en vert ou en rouge

Demande de l'utilisateur du 2026-12-29.

- **R-1970** Dans la fenêtre du Dreamfitting (`FittingShop`), le nom d'un ensemble est en vert si le personnage en a toutes les pièces, où qu'elles soient rangées (R-1960), en rouge s'il en manque au moins une. Il garde sa couleur si aucune de ses pièces ne compte dans une tenue suivie, ou si ce que le personnage possède n'est pas lu. Une pièce que la tenue ne compte pas ne change rien. L'ensemble est reconnu à son nom ou à celui de la tenue qui a les mêmes pièces ; dans le doute, il garde sa couleur. Les objets seuls suivent R-1960.
- **R-1971** Même réglage que R-1961 et même exception que R-1962.

## F208 — Ce qui manque, en rouge aussi à l'hôtel des ventes et dans le butin

Demande de l'utilisateur du 2026-12-29.

- **R-1980** R-1960 vaut aussi pour les échanges de Triple Triade et des îles célestes, la remise des objets collectionnables, l'hôtel des ventes (recherche et résultats), le partage du butin et les fenêtres de récompenses (quêtes, ALÉAs, Gold Saucer, exploration cosmique, JcJ). Même réglage (R-1961), même exception (R-1962). Les fenêtres de mirage n'en sont pas : on y voit surtout ce qu'on possède.

## F209 — Un symbole plutôt qu'une couleur

Demandes de l'utilisateur du 2026-12-29 : le rouge cachait la rareté des armes dans les échanges ; le symbole essayé pour elles est ensuite étendu à tous les noms.

- **R-1990** Partout où F206, F207, F208 et F210 disent d'un nom qu'il est « en rouge » ou « en vert », il est précédé d'un symbole de la police du jeu, choisi par l'utilisateur : une étoile vide et rouge (☆) ou une étoile pleine et verte (★), une seule par nom. Le nom garde toujours sa couleur et son contour. Un texte dont les codes ne se lisent pas n'est pas touché. Essayés et écartés : le nom coloré, le contour coloré (un nom bleu passait pour un violet) et l'icône de l'objet teintée.
- **R-1991** Le texte écrit est celui du jeu, à l'identique, après le symbole ; un symbole du mod déjà présent dans ce texte est remplacé, jamais doublé. Le texte d'origine revient quand la marque n'a plus lieu d'être et à l'arrêt du mod. Rien d'autre n'est écrit.

## F210 — Ce qui est obtenu, en vert

Demande de l'utilisateur du 2026-12-29, pour le spécialiste des cartes du Gold Saucer.

- **R-2000** Dans les fenêtres de R-1960 et R-1980, le nom de ce qui se collectionne et qui est débloqué est en vert. Ce qui manque reste en rouge ; ce qui est rangé quelque part sans avoir été utilisé garde sa couleur. Une pièce d'équipement n'est jamais en vert.
- **R-2001** Une pochette de cartes est en vert si toutes ses cartes sont obtenues, en rouge sinon, même s'il y en a une dans les sacs. Elle garde sa couleur si les cartes ne sont pas suivies.

## F211 — Les souhaits, en jaune

Demande de l'utilisateur du 2026-12-29.

- **R-2010** Dans les fenêtres de F206 à F210, une étoile pleine et jaune (★) précède tout ce qui est dans la liste de souhaits du personnage, à la place de l'étoile rouge et quel que soit l'onglet où le souhait a été fait : objet de collection, arme, outil, pièce de tenue, poisson, objet fabriqué. Elle précède aussi ce qui mène à un souhait : l'objet dont on tire un rouleau d'orchestrion, la pochette ou le coffre qui le contient, l'ensemble incomplet du Dreamfitting dont une pièce est souhaitée. Un objet rangé mais pas encore utilisé reste souhaité, donc en jaune, tant qu'il est dans la liste ; ce qui est obtenu est en vert. Un nom que le jeu a coupé garde l'étoile de son nom entier ; si celui-ci n'est pas connu, il n'est en jaune que si tous les objets possibles sont souhaités. L'étoile suit la liste aussitôt.

## F212 — Les étoiles dans l'outil de mission

Demande de l'utilisateur du 2026-12-29.

- **R-2020** Dans l'outil de mission et l'outil de raid, le nom d'une instance est précédé d'une étoile jaune si elle donne un objet souhaité (R-2010), sinon rouge s'il lui reste un objet de collection manquant. Quand tout est obtenu, il n'y a pas d'étoile (demande de l'utilisateur) : le vert de R-2000 ne vaut pas ici. L'équipement ne compte que s'il est souhaité. Un objet gagné mais pas encore utilisé ne manque plus. Pas d'étoile sans objet de collection suivi, si ce que le personnage possède n'est pas lu, ou si le nom désigne des instances qui ne sont pas du même avis. Ce que les réglages cachent (divulgâcheurs) ne compte pas. Même réglage que R-1961, même exception que R-1962.

## F213 — Seulement les souhaits, sauf demande

Demande de l'utilisateur du 2026-12-29 : des étoiles rouges partout sont de trop.

- **R-2030** Trois réglages *Général*, un par étoile, valent pour toutes les fenêtres de F206 à F212 : la jaune (souhaits, celui de R-1961), active par défaut, la rouge (ce qui manque), type par type depuis F225, et la verte (ce qui est obtenu), inactives. Ils sont indépendants et s'appliquent aussitôt. Sans l'étoile jaune, un objet souhaité est traité comme les autres. Sans aucune des trois, rien n'est écrit dans ces fenêtres.

## F214 — Le récapitulatif en deux onglets

Demande de l'utilisateur du 2026-12-29.

- **R-2040** Sous l'avancement global, le récapitulatif a deux onglets, « Par catégorie » et « Par extension ». Chacun montre sa liste, avec ses en-têtes et son tri (R-1020), sur toute la hauteur restante. Le premier est montré au départ ; le dernier choisi est enregistré.

## F215 — Les étoiles dans le carnet d'artisanat

Demande de l'utilisateur du 2026-12-29.

- **R-2050** Dans le carnet d'artisanat, le nom d'une recette a la même étoile que l'objet qu'elle donne aurait dans une boutique (R-1960, R-2000, R-2010), dans la liste comme dans le détail ; les ingrédients aussi. Mêmes réglages que R-2030, même exception que R-1962.

## F216 — Une barre pour les contenants

Demande de l'utilisateur du 2026-12-29.

- **R-2060** Dans la fiche d'un contenant (coffre, pochette de cartes, carte au trésor), une barre de progression suit le nombre de R-1201 et R-826, sur la même ligne. Elle a la forme et les couleurs choisies pour toutes les barres, celle d'une barre pleine comprise (R-1611). Sans nombre, pas de barre ; si la place manque, le nombre reste seul.

## F217 — La barre des contenants dans l'infobulle du jeu

Demande de l'utilisateur du 2026-12-29 ; rien d'autre n'est ajouté aux infobulles, déjà chargées.

- **R-2070** Dans l'infobulle du jeu, la description d'un contenant (R-2060) commence par ce qui en est obtenu sur le total (R-1201). Une seule fois, même si un autre plugin ajoute ou déplace du texte. Rien pour les autres objets, ni pour un contenant dont rien n'est suivi ou que les réglages cachent.
- **R-2071** Un réglage *Général*, actif par défaut. Exception à R-94, confinée à `Zenith.Ui.Native.ItemTooltip` : elle ne change que les textes du nom (R-2080) et de la description, avant que le jeu mette l'infobulle en page, et seulement s'ils commencent comme ceux de l'objet survolé. Le réglage ne vaut que pour la barre.
- **R-2072** Une ligne sans ombre, le libellé à gauche et le nombre à droite (vert quand tout est obtenu), puis une barre fine sur toute la largeur de la description, avec la forme et les couleurs choisies (R-1611). Essayés et écartés : des carrés, une barre à côté du nombre, le texte écrit dans la barre. Si un autre plugin écrit avant elle, sa place n'est pas connue : le nombre est écrit à la place, rouge à zéro, jaune ensuite, vert quand tout est obtenu. La barre est retirée avec la fenêtre du jeu et à l'arrêt du plugin.

## F218 — L'étoile dans l'infobulle du jeu

Demande de l'utilisateur du 2026-12-29.

- **R-2080** Dans l'infobulle du jeu, le nom d'un objet est précédé de l'étoile qu'il aurait dans une boutique (R-1960, R-2000, R-2010), avec les réglages de R-2030, où que l'objet soit survolé. Une seule étoile, et aucune ligne de plus.

## F219 — Le journal de bord

Demande de l'utilisateur du 2026-12-29 : savoir quoi faire dans la zone où l'on est, sans ouvrir plusieurs onglets.

- **R-2090** Une petite fenêtre dit ce qui reste à faire dans la zone où est le personnage. Elle s'ouvre à la demande, par le bouton rond de la fenêtre principale (une page, dorée et cerclée d'or tant que le journal est ouvert), ou d'elle-même (R-1933, R-2140). Elle porte le nom de la zone et suit le personnage quand il en change.
- **R-2091** Dans l'ordre : les vents éthérés, le carnet d'exploration, les quêtes (R-2096), les poissons du carnet, puis les souhaits vendus ou échangés ici, avec le marchand. Seules les quêtes disponibles sont nommées ; le nombre compte toutes celles qui commencent ici, sauf les répétables et celles qui ne sont plus accessibles. Un poisson est dans toutes les zones où il se pêche. Une section terminée n'est pas montrée.
- **R-2092** Tout est montré, la liste défile (la limite de 8 lignes par section a été retirée à la demande de l'utilisateur). Chaque section comptée a sa barre (R-2060). D'abord ce qui est accessible maintenant (en vert), puis bientôt (en jaune, R-1211), puis sans condition, puis le reste. Un poisson dépend de l'heure et de la météo de la zone, un point de vue de l'heure seulement. Un clic ouvre la fiche, le bouton de carte montre l'endroit.
- **R-2093** Un onglet non suivi (R-920) n'a pas de section ; les divulgâcheurs (F92) et les règles du suivi (F110) valent ici aussi.
- **R-2094** En haut, toujours visible, une barre réunit les vents, les points de vue, les quêtes et les poissons de la zone, terminés compris ; les souhaits n'ont pas de total et n'y comptent pas. Un clic sur le titre d'une section la replie ou la déplie ; son nombre reste dans le titre, et le choix est gardé d'une session à l'autre et d'une zone à l'autre.
- **R-2096** Les quêtes sont en deux sections : « Quêtes importantes » (épopée, chroniques, déblocage, tribus, métiers, compagnies, événements, selon R-583, leur type après le nom sauf pour celles de déblocage, dont l'icône est bleue), puis « Quêtes annexes ».
- **R-2095** Réglages *Journal de bord* (R-2280) : une case par section, toutes actives au départ. Une section masquée ne compte pas dans la barre du haut. L'engrenage de la fenêtre y mène.

## F220 — Une seule fenêtre pour le butin et pour la zone

La fenêtre, appelée d'abord « À faire ici », est devenue le « Journal de bord » à la demande de l'utilisateur.

Demande de l'utilisateur du 2026-12-29 : réunir les fenêtres de F203 et de F219, et pouvoir les masquer après un délai.

- **R-2100** La même fenêtre montre le butin dans une instance, ce qui reste à faire (F219) dans une zone, et les deux, butin d'abord, dans une opération sur le terrain (R-1950). Tout vaut pour les deux : bord de l'écran (R-1934), hauteur selon le contenu, barre du haut (le butin suivi y compte), sections repliables, engrenage. Les sections du butin repliées le restent jusqu'à l'arrêt du plugin. La case « Masquer ce que je possède » n'est là que pour un butin. Ouverte d'elle-même pour un butin (R-1933), elle se ferme à la sortie ; ouverte par le joueur, elle reste et suit le personnage.
- **R-2101** Réglage *Journal de bord* (R-2280) : masquer la fenêtre après 5 s à 5 min, ou jamais ; 5 s par défaut (R-2281). Le délai repart de zéro quand la souris est sur la fenêtre, à chaque ouverture et à chaque changement de lieu ; le temps où le jeu la cache ne compte pas. Une fenêtre demandée par le joueur et masquée par le délai revient au changement de zone suivant ; fermée par le joueur, elle ne revient pas.

## F221 — Rappels

Demande de l'utilisateur du 2026-12-29 : la fenêtre rappelle ce qui peut être relancé.

- **R-2110** En haut de la liste, hors des instances, une section repliable « Rappels » : chaque servant sur sa ligne (ceux qui sont revenus d'abord), la mission de l'escouade, la prochaine carte au trésor. En vert ce qui est prêt, sinon le temps restant ; le titre dit combien de lignes sont prêtes. Elle ne compte pas dans la barre du haut.
- **R-2111** Les dates sont lues dans la mémoire du jeu, jamais demandées au serveur. Les dernières vues sont gardées pour chaque personnage. Ce que le jeu n'a pas encore dit est « pas encore connu » ; l'escouade n'a pas de ligne tant qu'aucune mission n'a été vue. Un servant sans métier ou non disponible n'est pas compté.
- **R-2113** Une ligne : une icône (métier du servant, grande compagnie, coffre), le nom, l'état à droite et une fine barre de l'attente écoulée : la durée de la tâche du servant (`RetainerTask`), 18 h pour l'escouade et la carte.
- **R-2112** Réglages *Journal de bord* (R-2280) : une case pour tous les rappels, décochée au départ (R-2281), et une pour chacun, cochées.

## F222 — L'emote d'un point de vue

- **R-2120** Dans la fenêtre de la zone, la ligne d'un point de vue porte l'icône de l'emote demandée par le carnet d'exploration, avant la loupe ; son nom est dans l'infobulle. Un clic l'exécute, comme dans la fenêtre d'emotes du jeu ; rien ne se passe si le jeu la refuserait. Exception de R-98, dans `ItemMenu`, à la demande de l'utilisateur du 2026-12-29 : jamais sans clic.

## F223 — La météo des points de vue

- **R-2130** Les 80 points de vue d'A Realm Reborn demandent aussi une météo, que les fichiers du jeu ne donnent pas (constaté par l'utilisateur sur l'Astalicia, 2026-12-29). Elle vient du Consolegameswiki, dans `VistaWeather.csv` (`AdventureId,Weathers`), chaque ligne contrôlée par le nom et les météos possibles de la zone. Un point est vert quand l'heure et la météo y sont ensemble, jaune quand ce sera le cas dans le délai de R-1211 : fenêtre de la zone, onglet et cartes. La fiche a une ligne « Météo », colorée à part des heures.

## F224 — Le journal s'ouvre quand quelque chose devient possible

- **R-2140** Le journal s'ouvre de lui-même quand un rappel devient prêt, ou quand un point de vue ou un poisson non obtenu de la zone devient faisable (heure et météo) ; déjà ouvert, son délai repart. En arrivant dans une zone, un point de vue déjà faisable compte, pas un poisson : il y en a presque toujours un. Ce qui a déjà été signalé ne l'est plus tant que cela reste possible. Rien pendant un combat, une instance, une cinématique, une quête ou à la sonnette : c'est signalé après. Trois cases dans *Général*, actives au départ ; une section ou un rappel masqué n'ouvre rien. Ouvert ainsi puis masqué par le délai, il ne revient pas au changement de zone.

## F225 — Le suivi passif : l'étoile rouge, type par type

Demande de l'utilisateur du 2026-12-29.

- **R-2150** L'étoile rouge a une case par type dans *Général*, à la place du réglage unique de R-2030 : équipement (tenues, armes, outils), montures, mascottes, bardes, accessoires de mode, lunettes, coiffures, emotes, partitions, cartes, portraits. Aucune n'est cochée au départ. Seul ce qui manque dans un type coché a l'étoile, dans toutes les fenêtres de F206 à F218 ; un coffre ou une instance l'a si l'un de ses objets l'aurait. Une pochette suit les cartes.
- **R-2151** Un type coché a ses étoiles même si son onglet n'est pas suivi (R-922), ou si le suivi général est coupé : rien d'autre ne change dans Zenith. Ce que les règles de suivi (R-1127) ou les filtres globaux laissent de côté n'en a pas. Les étoiles jaune et verte ne changent pas.

## F226 — La météo que le jeu affiche

Retour de l'utilisateur du 2026-12-29 : l'heure et la météo d'un point de vue prêtaient encore à confusion.

- **R-2131** Dans la zone du personnage, la météo du moment est celle que le jeu affiche, lue en mémoire, pour les points de vue et pour les poissons du journal ; la prévision vaut pour les autres zones et pour la suite. La prévision a été comparée à celle du jeu pour toutes les zones (268 cas, aucun écart).
- **R-2132** Dans le journal, un point de vue qui n'est pas faisable dit ce qui manque : « attend » suivi des heures, de la météo ou des deux. Faisable, il montre ses heures et sa météo. Le survol donne toutes ses conditions.

## F227 — Des images sur toute la carte

Demande de l'utilisateur du 2026-12-29 : l'image d'une carte était parfois cachée par ses vignettes ou ses récompenses.

- **R-2160** L'image du fond couvre toute la largeur de la carte, recadrée en son milieu sans être déformée. Un voile sombre la couvre sous les textes de gauche, puis s'efface. L'emporte sur R-1642 et R-1873 pour la place de l'image, qui était calée à droite.
- **R-2161** Les réglages des étoiles disent ce que le joueur veut voir (sa liste de souhaits, ce qui manque à sa collection, ce qu'il possède), la couleur de l'étoile entre parenthèses.

## F228 — Contrôle des appels au serveur avant chaque commit

Demande de l'utilisateur du 2026-12-29.

- **R-2170** `tools/check_server_calls.py` lit le code source et refuse les membres de Dalamud, du jeu et de .NET qui peuvent atteindre un serveur, et tout appel à une structure du jeu qui n'a pas été relu. Il tourne avant chaque commit et chaque fusion, sur ce qui va être enregistré, puis sur GitHub. Les tests de sécurité refusent les mêmes membres de Dalamud dans le plugin compilé.

## F229 — Un raccourci clavier pour ouvrir Zenith

Demande de l'utilisateur du 2026-12-29. Le jeu garde ses raccourcis dans une liste fermée : en ajouter un demanderait d'écrire dans sa mémoire. Zenith a donc le sien, dans ses paramètres.

- **R-2180** *Général* a un champ pour le raccourci. Il se choisit comme dans le jeu : un clic dans le champ, puis les touches, avec Ctrl, Maj et Alt ou sans. Suppr ou Retour arrière l'enlève, Échap annule. Il n'y en a pas au départ.
- **R-2181** Le raccourci ouvre ou ferme la fenêtre, une fois par appui, si ces touches exactement sont enfoncées. Il ne fait rien pendant la saisie d'un texte, une cinématique, hors du jeu ou tant que Zenith se charge. Zenith lit le clavier sans rien y changer.
- **R-2182** Si le jeu se sert des mêmes touches, le champ dit pour quoi, avec le nom que le jeu lui donne : les deux actions auront lieu.

## F230 — Rouvrir la fenêtre où on l'avait laissée

Demande de l'utilisateur du 2026-12-29.

- **R-2190** « Page à l'ouverture » (R-420) propose d'abord « Dernière page visitée » : la fenêtre s'ouvre sur la page affichée en dernier, même après un redémarrage du jeu. Les paramètres ne comptent pas comme une page visitée. Si la page n'existe plus, c'est le récapitulatif. Le choix de départ ne change pas.

## F231 — Des onglets rangés où on les cherche

Demande de l'utilisateur du 2026-12-29.

- **R-2200** « Coffres et contenants » et « Cartes aux trésors » ne sont plus sous « Autres objets » : ce sont des onglets de la première ligne de la famille « Objets », après les teintures. « Jardinage » et « Aéronefs et sous-marins » passent de cette famille à la famille « Mobilier », à la fin de sa première ligne. L'emporte sur R-1221, R-1250 et R-1920 pour leur place.

## F232 — Les donjons aux trésors à part

Demande de l'utilisateur du 2026-12-29.

- **R-2210** Les donjons où mènent les cartes aux trésors quittent « Donjons » pour leur onglet, « Donjons aux trésors », sur la ligne des donjons à embranchements, sans fond, des défis et des raids. « Donjons » garde les donjons et les exercices des novices. L'emporte sur R-1060 et R-1780.
- **R-2211** Il s'ouvre en cartes, une par donjon, comme R-1781. Le jeu ne dit pas s'ils sont terminés (R-1061) : le pourcentage et le filtre « À faire » / « Terminés » suivent donc le butin de collection obtenu. Sans butin connu, la carte reste visible. L'onglet n'est pas dans le récapitulatif, comme R-1783.
- **R-2212** À la première ouverture, l'onglet reprend les choix faits pour « Donjons », comme R-1782, et les souhaits y passent.
- **R-2213** Le jeu ne donne pas d'illustration à ces donjons : le fond de leur carte est l'écran de chargement de leur zone, comme R-1873 (demande de l'utilisateur du 2026-12-30). Il en montre la région, et plusieurs ont le même : l'Aquapole et les trois d'Uznair, les deux du Lyhe Ghiah.

## F233 — Lisible dans tous les thèmes du jeu

Retour du premier utilisateur, transmis le 2026-12-30 : textes blancs et jaunes illisibles dans le thème clair.

- **R-2220** Un thème est clair si le texte principal du jeu (`UIColor`, ligne 1, dans le thème actif) y est sombre. Dans un thème sombre, aucune couleur de Zenith ne change.
- **R-2221** Dans un thème clair, les textes posés sur la fenêtre prennent les couleurs du jeu pour ce thème : principal (1), secondaire (2), étoile non cochée (4) ; les états ont les leurs (R-2223). Le compte écrit dans l'infobulle du jeu, qui suit aussi le thème, fait de même. Les images, les barres, les onglets et les boutons sont sombres dans tous les thèmes : leurs textes restent clairs. Les cartes : F235.
- **R-2222** Un texte a un contraste d'au moins 4,5 sur une fenêtre claire (crème, grise ou rose selon le thème, teintes mesurées sur une capture ou dans les textures du jeu) : une couleur du jeu trop pâle est assombrie. Une couleur choisie par l'utilisateur (le filtre, R-963) y est assombrie autant qu'il le faut, dans le texte seulement ; le réglage et les barres ne changent pas.
- **R-2223** Retour de l'utilisateur du 2026-12-30 : le vert, le jaune et le rouge du jeu, trop foncés, se confondaient avec le brun du texte. Dans un thème clair, les états sont donc en vert franc, en orange (à la place du jaune) et en rouge vif, sans contour. Leur contraste est d'au moins 3, pour garder la teinte.

## F234 — Se passer du journal de bord

Demande de l'utilisateur du 2026-12-30. Deux cases en tête de la page *Journal de bord* des paramètres (R-2280).

- **R-2230** « Afficher le journal de bord », décochée au départ à la demande de l'utilisateur, y compris pour qui avait déjà Zenith : décochée, la fenêtre se ferme, ne s'ouvre plus d'elle-même (R-1933, R-2140) et son bouton disparaît de la fenêtre principale. Les autres réglages du journal sont gardés.
- **R-2231** « Afficher le journal de bord en instance », cochée au départ, ne compte que si le journal est utilisé : décochée, le journal se ferme en entrant dans une instance ou une opération sur le terrain et ne s'y ouvre pas de lui-même, quel que soit R-1933. Celui que le joueur avait ouvert revient à la sortie. Un clic sur son bouton l'y ouvre quand même, jusqu'à la sortie.

## F235 — Les cartes dans les thèmes clairs

Demande de l'utilisateur du 2026-12-30. Rien ne change dans un thème sombre.

- **R-2240** Dans un thème clair (R-2220), le fond des cartes, celui des lignes de combats et de rangs et le voile posé sur l'image sont de la couleur de la fenêtre (R-2222), éclaircie de 35 % : le blanc, essayé d'abord, éblouissait (retour de l'utilisateur) ; les textes y sont foncés, avec un contour de cette couleur.
- **R-2241** Le voile clair est plus épais (84 % au lieu de 62 %), car une image sombre s'y voit davantage. La couleur d'une carte (cadre, lueur, pourcentage) est assombrie jusqu'à un contraste de 3.
- **R-2242** Les textes posés sur une image ou une barre (vignettes, paliers, objets demandés, « +N ») restent clairs, avec un contour noir.

## F236 — L'illustration d'un combat sur toute sa carte

Demande de l'utilisateur du 2026-12-30 : sur la page d'une extension de défis, l'illustration n'était qu'une vignette à gauche.

- **R-2250** Dans la page d'une série ou d'une extension (raids, raids en alliance, donjons, défis), l'illustration d'un combat couvre toute sa carte, comme R-2160 : nom et état de chaque version à gauche, sous le voile, butin contre le bord droit, quel que soit le nombre d'objets. Un clic sur la carte ouvre la fiche du combat, un clic sur une version la sienne. La carte d'un combat terminé est verte. L'emporte sur R-1725 pour la place de l'illustration.
- **R-2251** Dans les défis, les raids et les raids en alliance, la carte d'un combat ne montre pas l'équipement qu'il donne, à la demande de l'utilisateur du 2026-12-30 : il est sur la fiche. Les coffres et les matériaux restent. Les donjons gardent tout. L'emporte sur R-1725.
- **R-2252** Trois combats remplissent la fenêtre dans la page d'une série ou d'une extension, pour mieux voir les illustrations (demande de l'utilisateur du 2026-12-30). Un palier de quatre combats se fait défiler : l'emporte sur R-1944.

## F237 — Retenir les défis irréels d'une rotation à l'autre

Demande de l'utilisateur du 2026-12-30 : le jeu ne décrit que le défi irréel du moment (R-540) et vide les anciens. La liste se construit peu à peu ; elle sera intégrée au mod plus tard, rien ne l'affiche encore.

- **R-2260** À chaque chargement, le défi irréel du moment est ajouté à `unreal-trials.json`, dans le dossier de configuration : instance, mission, zone, illustration, niveau, extension, nom dans les quatre langues, jour et version du jeu où il a été vu. Un défi est reconnu à son instance et à son nom anglais, car le jeu pourrait reprendre le même numéro pour un autre. Rien n'en est jamais retiré, et le fichier ne dit rien du joueur. Un fichier illisible est mis de côté, pas écrasé.
- **R-2261** Pour chaque personnage, `unreal-<personnage>.json` retient, de la même façon, les défis irréels terminés pendant qu'ils étaient en place : simple lecture de la mémoire du jeu, toutes les dix secondes.

## F238 — L'icône des quêtes bleues

Retour de l'utilisateur du 2026-12-30.

- **R-2270** Une quête a l'icône de son genre dans le journal. Le jeu y donne celle des quêtes annexes (61411, jaune) à 913 quêtes bleues (`EventIconType` 8 ou 10) : elles prennent la même en bleu (61419), dans les listes, les fiches, les sources d'un objet et celles des PNJ. Une quête bleue d'un job ou d'une Grande Compagnie garde l'icône de celui-ci.

## F239 — Les réglages des onglets et du journal de bord

Demande de l'utilisateur du 2026-12-30.

- **R-2280** Les options du journal de bord, du butin à l'entrée d'une instance (R-1933) et des rappels quittent *Général* pour une page *Journal de bord* des paramètres. L'engrenage du journal ouvre cette page.
- **R-2281** Les rappels sont coupés et le journal se masque après 5 s par défaut. Ces deux réglages étaient déjà enregistrés avec leur première valeur : à la mise à jour, les rappels sont coupés pour tous, et « jamais » devient 5 s ; un autre délai choisi est gardé.
- **R-2282** La page *Onglets* a deux colonnes : les familles (R-1920) à gauche, les onglets de la famille choisie à droite. Les familles se déplacent aussi, ce qui vaut pour le rail et le récapitulatif ; les sous-onglets (R-1925) se déplacent entre eux, sous leur onglet. Un bouton rétablit l'ordre d'origine des deux. L'emporte sur R-522, R-1920 et R-1925 pour l'ordre.
- **R-2283** Un œil masque ou affiche une famille ou un onglet ; il est estompé quand c'est masqué, le nom l'est quand l'onglet n'est pas visible. Masquer une famille masque ses onglets, masquer un onglet masque ceux qui sont sous lui, et chacun retrouve son réglage ensuite. Rien n'est masqué au départ. Masquer ne change ni le suivi, ni les comptes, ni les notifications.
- **R-2284** Un onglet masqué n'est ni au-dessus des pages, ni dans le choix de la page d'ouverture ; une famille sans onglet visible quitte le rail. Un lien l'ouvre quand même : il est alors listé tant qu'il est affiché. S'il était la page d'ouverture ou la dernière vue, la fenêtre s'ouvre sur la page habituelle (R-923), ou sur les souhaits s'il ne reste aucun onglet.
- **R-2285** Chaque ligne d'onglet règle aussi son suivi (R-924) et sa notification avec son son (R-421). La liste par onglet quitte la page *Suivi* (R-2291) ; la page *Notifications* disparaît, et l'emplacement de la vignette (R-1685) va dans *Apparence*.
- **R-2286** Sous « Contenus annexes », chacune des six cartes (R-1640) a sa ligne et son œil : masquée, elle quitte la page. Si les six le sont, l'onglet aussi ; un lien vers la page les montre alors toutes. Une carte ne se déplace pas ; elle a une notification si elle a remplacé un onglet (R-1646), et son suivi reste celui de l'onglet. Un nom caché par l'anti-spoil (F92) l'est ici aussi.
- **R-2287** Les cinq règles de couleur (R-1128), qui ne valent que pour l'équipement, se règlent dans la page *Onglets*, sous les onglets de la famille « Équipement ». Les règles sur les classes et les extensions, qui valent pour tous les onglets, sont dans *Général* (R-2291). Leur effet et les choix enregistrés ne changent pas. L'emporte sur R-1120 pour leur place.
- **R-2288** Dans la page *Journal de bord*, le choix du butin (R-1933) est sur la ligne de « Afficher le journal de bord en instance », sans texte à lui, et grisé quand cette case est décochée. Les sections (R-2095) sont sous leur propre titre, « Sections à afficher dans le journal de bord ».
- **R-2289** « Masquer automatiquement le journal de bord » est une case, cochée au départ, avec le délai (R-2101) à côté, grisé quand elle est décochée ; « jamais » quitte la liste, et un « jamais » enregistré décoche la case. Les trois ouvertures de R-2140 ont leur titre, « Ouverture automatique ».
- **R-2290** L'équipement blanc, rose, vert, bleu et violet n'est pas suivi au départ, en plus de ce que dit R-1120 : une tenue dont chaque pièce est de ces couleurs ne l'est donc pas non plus (R-1123). À la mise à jour, qui n'avait jamais changé les règles reçoit les nouvelles ; les autres gardent les leurs.
- **R-2291** L'interrupteur général du suivi, la page de l'épopée (R-944) et les règles sur les classes et les extensions sont dans *Général* ; la page *Suivi* disparaît. L'emporte sur R-924 et R-1120 pour leur place.
- **R-2292** La page *Interface* des paramètres remplace *Apparence* : elle réunit l'anti-spoil (F92), « Marqueurs visuels » (R-1961, F240) et « Objets manquants » (R-2150), qui quittent *Général*, puis tout le contenu d'*Apparence*, sous ce titre. Elle défile.
- **R-2293** Les pages des paramètres, dans l'ordre : *Général*, *Interface*, *Catégories*, *Journal de bord*, *Débogage*. *Catégories* est le nouveau nom de la page *Onglets* (R-522, R-2282), trop vague au goût de l'utilisateur.
- **R-2294** Dans *Général*, le raccourci (R-2180) a sa section, « Raccourcis », et se nomme « Ouvrir Zenith ». Il ferme toujours la fenêtre si elle est ouverte.

## F240 — Les marqueurs visuels, montrés

Demande de l'utilisateur du 2026-12-30 : les réglages parlent de marqueurs visuels, plus d'étoiles, et un exemple montre au lieu de décrire.

- **R-2300** Les réglages de R-2030, R-2071 et R-2150 se nomment « Marqueurs visuels », « Objets souhaités », « Objets déjà obtenus », « Objets manquants » et « Progression des conteneurs au survol ». Aucun ne cite une étoile ni une couleur. Ils sont dans une seule section, et chacun a son exemple sur sa ligne, dans le cadre des descriptions : le marqueur du jeu, dans sa couleur, devant un vrai objet. Coupé, le marqueur disparaît aussitôt et l'exemple est estompé. Les types des objets manquants sont juste dessous, en retrait. (Un cadre commun sous les cases, essayé d'abord, ne disait pas quelle case agissait sur quoi.)
- **R-2301** L'objet est choisi parmi ceux du personnage : le premier souhait, un objet obtenu, un objet qui manque dans un type coché. Son infobulle, celle du jeu, porte donc le même marqueur. S'il n'y en a pas, un autre objet sert d'exemple, sans marqueur dans son infobulle. L'exemple se lit comme une ligne de boutique : un objet vendu ou échangé contre une seule monnaie est pris d'abord, avec son vrai prix à droite ; un objet que personne ne vend n'a pas de prix. L'anti-spoil (F92) vaut ici aussi.
- **R-2302** L'exemple de la progression est un contenant, commencé si possible, avec sa barre et son compte ; son infobulle les montre aussi (R-2070).
- **R-2303** Au départ, seul « Objets souhaités » est coché. La progression des conteneurs, active jusque-là (R-2071), est coupée aussi à la mise à jour, son premier défaut étant déjà enregistré.

## F241 — La recherche globale

Demande de l'utilisateur du 2026-12-30 : chercher partout à la fois, pour retrouver une chose par son nom et pour explorer à partir d'une instance, d'une monnaie ou d'un PNJ.

- **R-2310** Un champ « Rechercher » est au milieu de la barre de titre, quelle que soit la page. Les résultats remplacent la page tant qu'il contient un texte ; vidé, la page d'avant revient. Ils sont groupés par onglet : d'abord les noms, le groupe du meilleur résultat en tête, puis « En rapport ». Les onglets masqués (F239) viennent après tous les autres, sous « Onglet masqué ». La page n'est jamais la « dernière page visitée ».
- **R-2311** Il faut deux lettres, ou un seul caractère chinois ou japonais. La recherche part 150 ms après la dernière frappe, sur un autre fil : le jeu ne l'attend pas.
- **R-2312** Un groupe commence par le nom exact, puis les noms qui commencent par le texte, puis ceux dont un mot commence ainsi, puis les autres.
- **R-2313** « En rapport » : les lignes dont une source nomme le texte, et celles dont l'objet vient d'une instance, d'un ALÉA, d'un monstre, d'un coffre, d'une quête, d'un vendeur, d'une zone ou s'échange contre une monnaie de ce nom. La colonne « Sources » dit laquelle. Ni les prix, ni les niveaux, ni le métier d'une recette ne se cherchent. Une ligne trouvée par son nom n'y est pas répétée. La liste des provenances est lue à la première recherche, en arrière-plan ; d'ici là, la page le dit.
- **R-2314** Un groupe montre 5 lignes, puis « Tout afficher » ; seul, il est entier. Jamais plus de 300 lignes par groupe : « 300+ » invite à préciser.
- **R-2315** Quand les autres langues sont actives (R-1490), les noms et les provenances se trouvent dans toutes les langues du jeu.
- **R-2316** Ce que l'anti-spoil (F92) masque n'est ni montré ni compté, provenances comprises. Les contenus exclus par les filtres généraux non plus.
- **R-2317** Un clic ouvre la fiche, la flèche ouvre la ligne dans son onglet. Une instance déjà dans son propre onglet n'est pas répétée par l'onglet qui les réunit.
- **R-2318** Pendant une recherche, Échap l'annule au lieu de fermer la fenêtre, où que soit le curseur ; sans recherche, elle la ferme. (Rendre le clavier au champ, essayé, a été retiré à la demande de l'utilisateur.) Le bouton de fermeture ferme toujours. Pendant qu'on écrit ailleurs (discussion), Échap ne touche pas à la recherche.

## F242 — Les couleurs épargnent les tenues

- **R-2320** Une case, « Sauf pour les tenues et leurs pièces associées », est en retrait sous « Ne pas suivre les équipements blancs » (R-2287) ; elle vaut pour les cinq couleurs. Cochée au départ, y compris à la mise à jour : une tenue, et un équipement qui fait partie d'une tenue, sont suivis quelle que soit leur couleur. Les règles sur les classes et les extensions valent toujours pour eux. Décochée, R-1123 et R-2290 s'appliquent comme avant.
- **R-2321** La section des couleurs se nomme « Filtres de l'onglet », et chaque case dit « Ne pas suivre les équipements blancs », etc. Les bilans gardent le nom court.

## F243 — Les onglets de la recherche globale

- **R-2322** Dans la page *Catégories*, une loupe à côté de l'œil inclut ou exclut une famille ou un onglet de la recherche globale (F241). Exclure une famille exclut ses onglets, exclure un onglet exclut ceux qui sont sous lui, et chacun retrouve son réglage ensuite. La loupe est estompée quand l'onglet n'est pas cherché, et son infobulle dit pourquoi si cela vient d'au-dessus. Tout est cherché au départ ; masquer un onglet ne l'exclut pas. Les cartes des contenus annexes suivent leur onglet.
- **R-2323** Dans les résultats, un onglet placé sous un autre est nommé avec lui : « Autres objets / Autre ».
- **R-2324** Un nombre entier, précédé ou non de « # », trouve l'objet qui a cet ID, et ce qu'il débloque, avant tout nom qui contient ce nombre. L'ID doit être complet, d'au moins deux chiffres ; ceux des quêtes, PNJ ou instances ne sont pas cherchés.

## F244 — Partager un point d'une carte

- **R-2330** Sur la carte d'une fiche, un clic droit sur un repère propose « Partager » : le drapeau du joueur est posé à cet endroit sans ouvrir la carte, et `<flag>` s'ajoute à sa ligne de discussion. Rien n'est envoyé : le joueur choisit le canal et valide. Le drapeau précédent est remplacé, le jeu n'en garde qu'un. Le clic gauche ne change pas (R-1192).

## F245 — Les éthérites sur les cartes

- **R-2340** Les cartes des fiches montrent les éthérites que le jeu y dessine, sous les repères ; les petites éthérites des villes n'y sont pas. Une carte sans repère n'est toujours pas montrée.
- **R-2341** Un clic téléporte le personnage, avec l'incantation et le prix du jeu ; l'infobulle donne ce prix, relu quand le joueur change de zone. Rien ne se passe si le jeu refuse la téléportation (combat, instance). Jamais sans clic. Le clic droit partage l'éthérite (R-2330).
- **R-2342** Une éthérite qui n'est pas activée, ou où l'on ne peut pas aller, est estompée et ne réagit pas au clic gauche.

## F246 — Les zones sur les cartes

- **R-2350** Sur les cartes des fiches, un disque montre l'étendue d'un lieu, à l'échelle, sous les éthérites et les repères. Il est purement visuel : il ne réagit pas à la souris et ne sort pas de la carte.
- **R-2351** Lieux de pêche, au harpon compris : le rayon du jeu (celui de la table, divisé par 7), en bleu.
- **R-2352** ALÉA : la taille de leur zone dans les fichiers du jeu, en violet ; aucun disque sans taille vraisemblable.
- **R-2353** Monstres : le jeu ne donne pas d'étendue. Les points d'apparition connus à moins de 60 m l'un de l'autre sont réunis dans un disque rouge, avec 15 m de marge ; un point seul n'en a pas.

## F247 — La taille des repères

- **R-2360** Les repères et les éthérites des cartes ont 38 pixels de côté sur la carte entière, et rétrécissent à chaque cran de zoom jusqu'à 20 au plus près. La surface qui réagit à la souris suit.

## F248 — La fiche d'un repère

- **R-2370** Le clic droit sur un repère (R-2330) propose aussi « Ouvrir la fiche », vers la même page ou la même quête que la ligne du lieu. Un repère qui réunit plusieurs lieux a une entrée par fiche, avec son nom, douze au plus. Un repère sans fiche, ou dont la fiche est celle déjà ouverte, n'a que « Partager » ; les éthérites aussi.

## F249 — Corrections de la revue

- **R-2380** Les fichiers de suivi d'un personnage (objets possédés, collections, défis irréels, rappels, niveaux) ne sont écrasés que s'ils ont pu être lus. Sinon l'ancien est renommé en `.unreadable` au premier enregistrement, et le journal le dit. Un accès refusé n'arrête jamais le suivi.
- **R-2381** Les prix des éthérites (R-2341) sont relus une fois la nouvelle zone chargée, jamais pendant l'écran de chargement, où le jeu ne donne aucune liste.
- **R-2382** La recherche de nouveautés (R-424) attend que les vues du personnage soient préparées (R-1910) : c'est elle qui les calculait, d'un coup, au chargement. Ce qui est obtenu avant n'est pas annoncé. Les rappels du journal de bord (R-2140) attendent de même.
- **R-2383** Le fichier des collections d'un personnage est lu en arrière-plan ; en attendant, tout se passe comme sans personnage.

## F250 — L'icône de Zenith

- **R-2390** Dans le rail (R-1920), le récapitulatif porte l'icône de Zenith, embarquée en 96 pixels ; celle du jeu la remplace tant qu'elle n'est pas lue.

## F251 — Les règles de suivi, en toutes lettres

- **R-2400** Dans *Général*, les règles sur les classes et les extensions suivent directement les autres cases, sans titre ; chacune se lit seule : « Ne pas suivre le contenu des… ». L'emporte sur R-2291 pour leur présentation. Les pieds de liste gardent les noms courts (R-1125).
- **R-2401** « Afficher la page Épopée » est la première case de sa catégorie, avant le suivi général.
- **R-2402** Ce que coupe le suivi général est dans l'infobulle d'un « ? » grisé et sans action, après sa case ; elle dit aussi que la liste de souhaits est gardée (R-923).
- **R-2403** Couper le suivi général ne coupe ni les notifications (R-424, R-264) ni les recommandations (F39) : la page des recommandations reste dans le rail, et les règles du suivi (F110) valent toujours pour les notifications. Un onglet dont le suivi est coupé (R-924) n'a toujours ni l'un ni l'autre. L'emporte sur R-922 et R-923.

## F252 — Ouvrir un rangement n'annonce rien

- **R-2410** Une arme, un outil, une pièce ou une tenue n'est annoncé que si le personnage vient de recevoir l'objet : il est dans ses sacs, son arsenal ou sur lui, et n'avait encore été vu nulle part. Ce qui n'apparaît que dans un rangement (bahut, coiffeuse mirage, sacoche, servant) y était déjà, quel que soit le temps que met le jeu à le donner ; ce qu'on en sort n'est pas nouveau non plus. Une tenue reçue entière compte pour ses pièces. L'emporte sur R-262 et R-645.

## F253 — Le Dreamfitting montre toujours tout

- **R-2420** Dans la fenêtre du Dreamfitting, les trois marqueurs (possédé, souhaité, manquant) sont toujours là, quels que soient les réglages : marqueurs (R-2030, R-2150), suivi général, onglets et règles de suivi, filtres globaux, options des tenues. Un ensemble est possédé si le personnage a toutes ses pièces, où qu'elles soient rangées ; une pièce d'équipement seule est possédée de même, ce qui l'emporte ici sur R-2000. Un souhait passe avant le manque, jamais avant la possession. Rien n'est dit tant que la possession n'est pas lue. Les autres fenêtres suivent toujours les réglages. L'emporte sur R-1970 et R-1971.

## F254 — Le support multilingue, avec les réglages du suivi

- **R-2430** Dans *Général*, « Activer le support multilingue » (R-1490, toujours inactif par défaut) vient juste après « Suivre ma progression », sans section à lui. Ce qu'il apporte et ce qu'il coûte est dans l'infobulle d'un « ? » grisé et sans action, après sa case, comme R-2402 : une phrase courte par ligne, et « jusqu'à environ 150 Mo de RAM en plus » pour le coût. L'emporte sur R-1490 pour la place du texte.
- **R-2431** « Page à l'ouverture » (R-420) est en tête de la page *Interface*. L'emporte sur R-420 pour sa place.
- **R-2432** La section « Raccourcis » (R-2294) est la dernière de *Général*.

## F255 — Le raccourci ouvre la fiche de l'élément survolé

- **R-2440** Si le raccourci (R-2180) est pressé alors que le jeu montre l'infobulle d'un objet, dans une fenêtre du jeu ou de Zenith, il ouvre la fiche de cet objet, comme R-1700, au lieu d'ouvrir ou de fermer la fenêtre. Sa qualité ne compte pas. Un objet de quête ou inconnu, ou aucun objet : le raccourci agit comme R-2181, dont les autres conditions valent toujours. Simples lectures.
- **R-2441** Remplacée par R-2460.
- **R-2442** Dans les fenêtres de Zenith, toute ligne ou carte qui ouvre une fiche l'ouvre aussi au raccourci, même si un clic la déplie. Elle passe avant l'objet de R-2440. Une ligne masquée ou un titre n'ouvre rien. Quand une fenêtre se ferme, ce qui était survolé est oublié.
- **R-2443** Dans les fenêtres du jeu, une monture, une mascotte, un accessoire de mode, des lunettes ou un sort de mage bleu dont l'infobulle est affichée ouvre sa fiche de même. Toute autre action n'ouvre rien : le raccourci agit comme R-2181. Simple lecture de ce que Dalamud dit survolé.

## F256 — Le raccourci au survol du monde

Demande de l'utilisateur du 2026-12-30.

- **R-2450** Le raccourci agit aussi sur ce qui est sous la souris dans le monde, si rien ne l'est dans une fenêtre (R-2440 à R-2443). Un PNJ ouvre sa fiche. Une mascotte, la sienne ou celle d'un autre, ouvre la fiche de la mascotte, qui dit où la trouver. Un familier, un chocobo, un compagnon de mission, un servant, une éthérite, un meuble et tout le reste n'ouvrent rien : le raccourci agit comme R-2181. En combat, le monde ne compte jamais, quel que soit le réglage de R-2456.
- **R-2451** Une seule classe (`WorldHover`) utilise le service de ciblage de Dalamud, pour une seule lecture : ce qui est sous la souris, au moment de l'appui. La cible du joueur n'est ni lue ni changée. Les deux contrôles le vérifient.
- **R-2452** Un monstre ouvre toujours sa fiche de monstre. S'il est aussi une bête du dresseur, le haut de cette fiche nomme la bête, avec son état, et mène à la sienne : une seule réponse au raccourci, l'autre à un clic. Le lien vient des provenances des bêtes et vaut pour toute fiche de monstre, d'où qu'on l'ouvre.
- **R-2453** Un autre joueur ouvre la fenêtre « Examiner » du jeu, par la même fonction que son menu. C'est une demande au serveur : une par appui, jamais en JcJ ni en combat, jamais sur soi.
- **R-2454** Un point de récolte ouvre une fiche : son type, son niveau, son lieu et les objets qu'il peut donner. Ce qu'il cache ou ne donne que sous condition n'est pas distingué.
- **R-2455** Dans une instance, un coffre ouvre le butin de l'instance, à la partie du combat ou des coffres dont il dépend quand elle est connue (`DungeonCoffer.csv`, de LuminaSupplemental) ; dans une zone d'exploration, la fiche de la zone. Ailleurs, rien : son contenu n'est pas connu.
- **R-2456** Réglage *Général*, actif par défaut : en combat, le raccourci ne fait rien et aucune fenêtre de Zenith ne s'ouvre, d'où que vienne la demande ; une commande ou un clic le dit dans le journal de discussion. Ce qui est déjà ouvert le reste et s'utilise encore. Le journal de bord, les notifications et les marqueurs ne changent pas.

## F257 — Choisir ce que le raccourci ouvre au survol

Demande de l'utilisateur du 2026-12-30.

- **R-2460** *Général* a une section sous les raccourcis, avec une case par type : objets, éléments de collection (R-2443, et les mascottes du monde), listes et cartes de Zenith (R-2442), PNJ, monstres, bêtes, joueurs, points de récolte, coffres. Toutes sont cochées par défaut, et un type ajouté plus tard le sera aussi. Au survol d'un type décoché, le raccourci agit comme R-2181. Un objet montré par une ligne de Zenith suit la case des objets quand celle des listes est décochée.
- **R-2461** Un monstre qui est aussi une bête ouvre la fiche du monstre, qui mène à la bête (R-2452). Si *Monstres* est décoché et *Bêtes* coché, il ouvre directement la fiche de la bête, une bête non obtenue d'abord ; les autres monstres n'ouvrent rien.

## F258 — Le raccourci sur une pièce miragée

Demande de l'utilisateur du 2027-01-01.

- **R-2470** Au survol d'une pièce d'équipement qui porte un mirage (R-2440), le raccourci demande quelle fiche ouvrir, au lieu d'ouvrir celle de la pièce. Le mirage est lu dans l'infobulle du jeu, partout où elle le donne ; le jeu n'en donne que le nom, et l'objet est retrouvé par lui, du même emplacement d'abord. Mirage absent ou inconnu : la fiche de la pièce, comme R-2440. Simple lecture.
- **R-2471** La question est une petite fenêtre, son titre sous la souris : la pièce, puis l'objet de son mirage, chacun avec son icône et son nom. Un clic, ou le raccourci sur la ligne, ouvre la fiche et ferme la question ; une autre fiche ouverte la ferme aussi. Fermée sans choix, elle n'ouvre rien.

## F259 — Le raccourci sur un joueur en selle

Demande de l'utilisateur du 2027-01-01.

- **R-2480** Au survol d'un joueur dans le monde (R-2450), le raccourci peut ouvrir, dans cet ordre : « Examiner » (R-2453), la fiche de sa monture, celle de son accessoire de mode. Ce qui n'a pas de fiche dans Zenith n'est pas proposé. Soi-même ne compte que si le jeu désigne son propre personnage sous la souris, pour la monture et l'accessoire, jamais pour « Examiner ». Rien en JcJ ni en combat. « Examiner » suit la case des joueurs, les deux fiches celle des éléments de collection (R-2460). La monture vient de Dalamud, l'accessoire de la mémoire du jeu, lue au moment de l'appui : simples lectures, rien n'est demandé au serveur.
- **R-2481** Une seule réponse possible s'ouvre sans question. À partir de deux, la petite fenêtre de R-2471 les propose, chacune avec son icône et son nom ; la ligne « Examiner » porte le nom du joueur et l'icône de son job. La demande au serveur ne part qu'au choix de cette ligne, si R-2453 le permet encore à ce moment.

## F260 — La seconde partie du carnet d'exploration

Demande de l'utilisateur du 2027-01-01, après un point de vue où le jeu ne disait rien : il n'était pas encore ouvert.

- **R-2490** Les points de vue 21 à 80 d'A Realm Reborn ne peuvent être notés qu'après les 20 premiers, puis une discussion avec Millith Ironheart (Vieille Gridania). L'état vient du jeu (`SightseeingLogUnlockState` : 0 sans carnet, 1 pour les 20 premiers, 2 pour tous), simple lecture ; un seul de ces points déjà vu prouve aussi l'ouverture. Sans personnage, ou tant que l'état n'est pas lu, rien n'est dit fermé. Les autres extensions ne sont pas concernées.
- **R-2491** La fiche d'un de ces points a une ligne « Condition », verte ou rouge : les 20 premiers, avec le nombre de vus ; quand ils le sont tous et que la suite est encore fermée, la discussion, avec la place et la fiche du PNJ.
- **R-2492** Tant que la suite est fermée, ces points ne sont jamais « faisables maintenant » : ni verts ni jaunes dans la liste, pas comptés en bas des cartes ; le survol d'une icône de carte dit cette condition. Le journal de bord ne les montre pas, ne les compte pas et ne s'ouvre pas pour eux ; ils y viennent dès que la suite est ouverte (demande de l'utilisateur du 2027-01-01). Dans la fiche, les heures et la météo gardent leur couleur.

## F261 — Le budget de la liste de souhaits

Demande de l'utilisateur du 2027-01-01 : voir la somme des devises nécessaires pour acheter tout ce qui est souhaité.

- **R-2500** Dans la page de la liste de souhaits, un bouton « Budget » montre, à la place de la liste, ce que coûtent les souhaits non obtenus ; le même bouton ramène à la liste. Il compte tous les souhaits : les filtres et la recherche sont ceux de la liste. Changer de page revient à la liste.
- **R-2501** Chaque devise est comptée seule, comme si tout ce qu'elle peut acheter l'était avec elle : un souhait vendu contre plusieurs devises compte en entier dans chacune (choix de l'utilisateur). Un prix fait de plusieurs devises compte dans chacune des siennes. Un objet souhaité deux fois compte une fois ; un objet déjà dans les sacs, l'arsenal, la sacoche ou chez un servant ne compte pas.
- **R-2502** Tout type de devise compte, en trois tableaux : les monnaies du jeu (gils, sceaux, mémoquartz, assignats…), les objets d'échange (totems, jetons, avoirs…) et l'équipement demandé en échange. Une ligne dit le total, ce que le personnage possède et ce qui manque ; son nom est vert quand rien ne manque et qu'aucun de ses souhaits n'a une condition non remplie : le vert dit que tout peut être acheté (demande de l'utilisateur du 2027-01-01). Le possédé est celui de R-1600.
- **R-2503** Quand un objet a plusieurs prix dans la même devise, le prix retenu est d'abord celui d'un vendeur accessible (R-1771), puis le plus simple, puis le plus bas. Un vendeur pas encore accessible compte quand même et le dit ; un rang d'ALÉA, que le jeu ne donne pas, n'est pas signalé. Les comptoirs des autres grandes compagnies ne comptent pas. Un prix sans vendeur connu ne sert qu'à défaut d'un autre.
- **R-2504** Un clic sur une devise déplie ses souhaits, le plus cher d'abord : le prix, le nom, le vendeur et son lieu ; l'infobulle dit le prix entier et les autres devises possibles. Un clic sur un souhait ouvre sa fiche.
- **R-2505** En bas, repliés, les souhaits qu'aucune boutique ne vend (butin, quête, artisanat, hôtel des ventes) : leur nombre dit que le total n'est pas complet. L'hôtel des ventes n'a pas de prix ici.
- **R-2508** Le budget est un tableau comme celui de la liste (demande de l'utilisateur du 2027-01-01) : un bandeau d'en-têtes qui ne défile pas (Devise, État, Nécessaire, Possédé, Manquant, Marchand), les chiffres alignés à droite sous leur titre, un titre par type de devise. Les souhaits dépliés suivent les mêmes colonnes, leur prix sous « Nécessaire ». L'état d'une devise dit « Achetable » (vert, R-2502) ou combien de ses souhaits sont bloqués (jaune) ; celui d'un souhait, « Bloqué » (rouge). L'aide est en haut, à la place de la recherche.
- **R-2509** Trois niveaux de retrait, icône comprise (demande de l'utilisateur du 2027-01-01) : le titre de section au bord, ses devises en retrait, leurs souhaits plus encore. Les souhaits sans prix sont au niveau des devises. Les autres colonnes ne bougent pas.
- **R-2506** Mis à jour quand les souhaits, l'inventaire, les devises ou les déblocages changent. Simples lectures. Tant que les vendeurs ne sont pas lus, la page le dit.

## F262 — Les autres conditions des quêtes

Demande de l'utilisateur du 2027-01-01 : la quête 70352 demande un rang de commandes spéciales, mais était dite disponible ; traiter ce cas, puis les autres critères du même genre.

- **R-2510** Certaines quêtes ont d'autres quêtes préalables, dans la feuille `QuestAcceptAdditionCondition` (jusqu'à trois nombres ; à partir de 65536, une quête). Elles s'ajoutent aux prérequis de R-561 : état, fiche et chaîne.
- **R-2511** Une quête n'est « Disponible » (R-562) que si toutes ses conditions sont remplies : rang de satisfaction d'un client de commandes spéciales (`SatisfactionNpc`, `SatisfactionLevel`), réputation d'une tribu, grade de grande compagnie (`GrandCompanyRank`), monture (`MountRequired`), déblocage du jeu. Une condition dont l'état n'est pas connu ne ferme rien. Un rang qui n'est pas lu vaut 0.
- **R-2512** La réputation : un rang supérieur, ou ce rang avec les points demandés. `BeastReputationValue` à 65535 demande tous les points du rang (les quêtes qui font monter de rang) ; 0, le rang seul (les quotidiennes).
- **R-2513** La fiche dit chaque condition, en vert ou en rouge tant que la quête n'est pas faite, avec l'état du personnage quand il ne suffit pas (« actuel : rang 3 », « 300 / 510 »).
- **R-2514** Un nombre sous 65536 dans la feuille de R-2510 est un déblocage du jeu, lu par `IUnlockState.IsUnlockLinkUnlocked`. Son nom est celui de la note de l'île de Lunule (`MKDLore`) qui le porte, sinon « un déblocage du jeu ».
- **R-2515** Quand `Quest.Unknown7` n'est pas nul, la première quête préalable n'a pas besoin d'être terminée : il suffit qu'elle soit à cette étape (255 : la dernière). Les autres quêtes préalables doivent toujours l'être.
- **R-2516** La maison demandée par une seule quête (67096) est dite dans la fiche, sans être vérifiée.
- **R-2517** Certaines conditions ne sont que sur le serveur, ni dans les feuilles ni dans les scripts (demande de l'utilisateur du 2027-01-01, quête 70329) ; leurs seuils viennent des wikis publics : rang de félicité de l'île (70181 : 9, 70265 : 12, 70299 : 15, 70329 : 19), rang de résistant (69481 à 69487 : 5, 6, 7, 8, 9, 9, 10), niveau de savoir (71054 : 40). Ils sont comparés au dernier niveau vu (R-1650). Un niveau jamais vu ferme la quête, et la fiche dit qu'il se lit sur place.
- **R-2518** Une quête de mage bleu demande le sort que la précédente envoie apprendre (paramètre `REWARD_AOZ_ACTION…` de cette dernière, un déblocage du jeu).
- **R-2519** Les quêtes 70181, 70299 et 70329 demandent aussi une vision de l'île : la fiche le dit, sans la vérifier.
- **Limites** Ne sont pas vérifiés : étages des donjons sans fond, notes des donjons à embranchements, missions et infrastructures de l'exploration cosmique, niveau de porteur du Mog postier.
