# Livrer une version

Le dépôt GitHub doit être **public** : sinon les joueurs ne peuvent rien télécharger.

1. Changer `<Version>` dans `src/Zenith.Plugin/Zenith.Plugin.csproj`.
2. Ajouter une section `## <version>` en haut de `CHANGELOG.md` : elle devient la note de livraison.
3. Commiter et fusionner dans `main`, puis poser l'étiquette :

   ```powershell
   git tag v0.1.0
   git push origin main v0.1.0
   ```

L'étiquette lance `.github/workflows/release.yml`, qui compile, passe tous les tests, puis publie sur GitHub :

- `latest.zip` : le plugin ;
- `repo.json` : la liste que Dalamud lit. Son adresse ne change jamais : `https://github.com/MiahNelah/Zenith/releases/latest/download/repo.json`.

Rien n'est publié si un test échoue, si l'étiquette ne correspond pas à la version du projet, ou si `CHANGELOG.md` n'a pas sa section.

L'adresse du dépôt n'est écrite que dans `README.md` et dans ce fichier : le reste la reçoit de GitHub.
Après une mise à jour majeure du jeu, il faut livrer une version compilée avec le nouveau Dalamud.
Ne pas joindre à la main un paquet compilé sur son poste : il contient le chemin du dossier, donc le nom du compte Windows. Celui de GitHub ne l'a pas.
