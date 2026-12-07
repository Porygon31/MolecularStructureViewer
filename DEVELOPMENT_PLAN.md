# MolecularStructureViewer — Plan de développement

## Objectif

Créer une application Windows en C# et WinForms capable de rechercher deux molécules par leur nom et d'afficher leurs formules topologiques 2D côte à côte, à partir de PubChem.

La V0.1 est limitée à la visualisation comparative. Les fonctionnalités d'analyse chimique, de similarité, de 3D, d'historique et de stockage sont hors périmètre pour l'instant.

## Environnement

- C# / .NET 10 (net10.0-windows).
- Windows Forms, Visual Studio 2026, Windows 10/11.
- Interface utilisateur en français ; noms des classes et méthodes en anglais.
- API PubChem PUG REST, requêtes HTTPS, HttpClient et System.Text.Json.
- Dépôt Git : https://github.com/Porygon31/MolecularStructureViewer.git

## Architecture cible

Conserver la solution et le projet existants ; adapter les chemins à l'arborescence réelle sans dupliquer le projet.

```text
MolecularStructureViewer/
├── MolecularStructureViewer.slnx
├── .gitignore
├── DEVELOPMENT_PLAN.md
└── MolecularStructureViewer/
    ├── MolecularStructureViewer.csproj
    ├── Program.cs
    ├── Forms/
    │   ├── MainForm.cs
    │   ├── MainForm.Designer.cs
    │   └── MainForm.resx
    ├── Controls/
    │   ├── MoleculeViewer.cs
    │   ├── MoleculeViewer.Designer.cs
    │   └── MoleculeViewer.resx
    ├── Models/
    │   └── Molecule.cs
    ├── Services/
    │   └── PubChemService.cs
    └── Resources/
```

- MainForm : fenêtre principale, mise en page et utilisation de deux instances de MoleculeViewer.
- MoleculeViewer : UserControl réutilisable, recherche et affichage indépendants.
- PubChemService : accès HTTP, résolution du CID et récupération du PNG.
- Molecule : données de la molécule (CID, nom de recherche et données binaires de son image).

## V0.1.1 — Initialisation du projet

- [x] Examiner le projet existant, sa solution et le framework cible.
- [x] Vérifier le dépôt Git, la branche courante et le .gitignore.
- [x] Organiser les dossiers Forms, Controls, Models, Services et Resources (si nécessaire).
- [x] Renommer Form1 en MainForm si ce n'est pas déjà fait, en conservant la cohérence des fichiers partiels Designer/resx et du point d'entrée.
- [x] Compiler et vérifier le lancement de l'application.

Au 6 décembre 2026, la branche locale `main` suit `origin/main` et pointe sur le même commit que la branche `main` sur GitHub (`5dad1c0`). Les exclusions de `.gitignore` ont été confirmées avec `git check-ignore` dans le dépôt local.

Validation : le projet compile et démarre sous Windows sans erreur ; le code existant est préservé.

## V0.1.2 — Interface graphique

- [x] Créer un TableLayoutPanel dans MainForm avec deux colonnes de 50 %.
- [x] Créer un UserControl MoleculeViewer réutilisable, compatible avec le designer Visual Studio.
- [x] Placer deux instances du contrôle côte à côte.
- [x] Dans chaque contrôle, afficher un titre, une PictureBox, un TextBox sous l'image, un bouton Rechercher et un Label d'état.
- [x] Configurer PictureBox.SizeMode = Zoom pour préserver les proportions.
- [x] Prévoir Dock/Anchor et une taille initiale de fenêtre d'environ 1200 × 750 ; la fenêtre doit être redimensionnable.
- [x] Permettre le déclenchement de la recherche avec la touche Entrée dans le champ correspondant.
- [x] Ajouter une StatusStrip discrète (état général et mention PubChem).

`MainForm` et `MoleculeViewer` ont été ouverts dans le concepteur Visual Studio. Les deux panneaux ont conservé la même largeur aux quatre tailles testées sous Windows, de 640 × 420 à 1350 × 825. Entrée et Rechercher déclenchent la même action dans le panneau concerné, avec un message local en attendant l'intégration de PubChem.

Validation : les deux panneaux occupent chacun la moitié de la fenêtre, se redimensionnent correctement et peuvent être utilisés indépendamment.

## V0.1.3 — Service PubChem

- [x] Créer PubChemService ; réutiliser un HttpClient plutôt que d'en recréer un à chaque requête.
- [x] Encoder les noms dans l'URL avec Uri.EscapeDataString et nettoyer les espaces.
- [x] Résoudre les identifiants CID depuis le JSON renvoyé par PubChem.
- [x] Télécharger la représentation 2D PNG à partir du CID retenu.
- [x] Rendre les opérations asynchrones avec async/await et CancellationToken.
- [x] Prévoir les signatures du service :
  - Task<int[]> GetCompoundIdsAsync(string name, CancellationToken cancellationToken)
  - Task<byte[]> GetStructureImageAsync(int cid, CancellationToken cancellationToken)
  - Task<Molecule?> SearchMoleculeAsync(string name, CancellationToken cancellationToken)

Endpoints :

```http
GET https://pubchem.ncbi.nlm.nih.gov/rest/pug/compound/name/diazepam/cids/JSON
GET https://pubchem.ncbi.nlm.nih.gov/rest/pug/compound/cid/3016/PNG
```

Si plusieurs CIDs sont renvoyés, retenir le premier pour cette version et signaler clairement que la recherche est ambiguë. Ne pas prétendre que le nom identifie toujours une structure unique. Si un nom français n'est pas reconnu, inviter l'utilisateur à essayer le nom anglais.

Documentation :
- https://pubchem.ncbi.nlm.nih.gov/docs/pug-rest
- https://pubchem.ncbi.nlm.nih.gov/docs/pug-rest-tutorial
- https://pubchem.ncbi.nlm.nih.gov/pcfe/docs/markdown/imaging-services.md

Validation : le service est capable de récupérer le CID et les octets PNG d'une molécule connue ; la fenêtre ne se bloque pas.

Le service renvoie `null` lorsqu'aucun CID ne correspond au nom. En cas de correspondances multiples, le résultat conserve le premier CID et expose `MatchCount` et `IsAmbiguous`. L'essai réel avec `diazepam` a récupéré le CID 3016 et un PNG 2D décodable de 300 × 300, avec la boucle WinForms active pendant les requêtes. Les essais simulés ont couvert l'encodage, les résultats multiples, le 404, la liste vide, le 503 et l'annulation des deux requêtes.

## V0.1.4 — Modèle et affichage

Modèle initial indicatif :

```csharp
public class Molecule
{
    // Identifiant PubChem.
    public int CID { get; set; }

    // Nom utilisé pour la recherche.
    public string Name { get; set; } = string.Empty;

    // Représentation 2D au format PNG.
    public byte[] StructureImage { get; set; } = Array.Empty<byte>();
}
```

- [x] Relier chaque bouton de recherche à son propre traitement asynchrone.
- [x] Vérifier la saisie avant toute requête.
- [x] Afficher un état de chargement et désactiver temporairement le bouton concerné.
- [x] Récupérer le CID et l'image via le service partagé.
- [x] Convertir les octets en image indépendante du flux utilisé pour la décoder ; disposer le flux et l'image temporaire.
- [x] Remplacer la PictureBox seulement en cas de succès et libérer l'ancienne image avec Dispose().
- [x] Réactiver le bouton même en cas d'erreur, notamment via finally.
- [x] Garantir que les recherches gauche et droite n'interfèrent pas.

Validation : deux molécules différentes s'affichent simultanément et chacune peut être remplacée sans toucher à l'autre.

L'essai WinForms avec PubChem a affiché `diazepam` (CID 3016) et `caffeine` (CID 2519), puis remplacé la structure de gauche par `oxazepam` (CID 4616) en conservant celle de droite. Les essais simulés ont confirmé le refus des saisies vides, l'indépendance des recherches simultanées, la conservation de la dernière image après échec et la libération des images remplacées.

## V0.1.5 — Gestion des erreurs

- [ ] Champ vide : demander une saisie valide.
- [ ] Molécule introuvable (HTTP 404 ou aucun CID) : message explicite.
- [ ] Plusieurs résultats : avertissement et indication du CID affiché.
- [ ] Échec réseau, délai d'attente, serveur indisponible ou surcharge : message adapté.
- [ ] PNG invalide : conserver l'ancienne image et afficher l'erreur.
- [ ] Annuler les opérations en cours à la fermeture et éviter les mises à jour de contrôles disposés.
- [ ] Distinguer le nom recherché du nom de la structure effectivement affichée, surtout en cas d'échec.

Validation : un échec de recherche ne fait pas planter l'application et laisse l'autre panneau intact.

## V0.1.6 — Tests et finalisation

- [ ] Compilation : dotnet build.
- [ ] Lancement Windows et vérification du designer Visual Studio.
- [ ] Recherche de diazepam, oxazepam, caffeine, dopamine.
- [ ] Affichage de deux molécules simultanément.
- [ ] Recherche avec la touche Entrée.
- [ ] Remplacement indépendant des molécules.
- [ ] Recherche d'un nom inexistant.
- [ ] Coupure Internet, délai d'attente et image invalide.
- [ ] Redimensionnement de la fenêtre.
- [ ] Recherches successives, contrôle de la libération des images et de la réactivité.
- [ ] Vérifier que .vs, bin, obj, fichiers locaux utilisateur et secrets ne sont pas versionnés.

Critère global : application Windows fonctionnelle, simple et stable permettant de visualiser et comparer deux formules topologiques 2D, sans fonctionnalités supplémentaires.

## Consignes de travail pour Codex

1. Lire ce document avant toute modification.
2. Examiner le projet réel et ses modifications Git ; ne pas écraser le travail existant.
3. Développer uniquement la sous-version explicitement demandée.
4. Commenter en français les portions de code dont le fonctionnement mérite une explication ; expliquer le raisonnement technique.
5. Préserver la compatibilité avec le designer WinForms et éviter les dépendances inutiles.
6. Compiler après chaque étape ; signaler ce qui n'a pas pu être testé.
7. Présenter les fichiers modifiés, les vérifications réalisées et les éventuels problèmes.
8. Ne pas passer automatiquement à la sous-version suivante ; attendre sa validation.
9. Ne pas effectuer de commit ou de push non demandé. Ne jamais forcer un push ou écraser l'historique.
10. Mettre à jour les cases de ce plan selon ce qui est effectivement terminé et vérifié.

## Évolutions possibles (hors périmètre V0.1)

Zoom et déplacement, formule brute, masse molaire, SMILES/InChI, historique SQLite, export PNG, superposition, différences structurelles, groupes fonctionnels, similarité de Tanimoto, représentation interactive 3D.

Ces fonctionnalités feront l'objet d'une roadmap distincte après validation de la V0.1.
