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

## V0.1.7 — Moteur de rendu vectoriel local et orientation moléculaire

### Objectif et périmètre

Remplacer la récupération du PNG par la génération locale de formules topologiques 2D en SVG, monochromes, dans un style de publication scientifique proche de Wikipédia. L'application reste en C#/.NET 10 WinForms : aucun moteur Python externe n'est prévu.

Les étapes V0.1.1 à V0.1.6 constituent l'historique de la première implémentation. Leurs références au PNG décrivent l'ancien pipeline et sont remplacées par les exigences ci-dessous à partir de la V0.1.7. Conserver leurs validations et états de checklist existants ; ne pas les déclarer terminés sans preuve.

PubChem fournit seulement les données chimiques (CID, nom, SMILES, formule, etc.). La génération du dessin ne nécessite aucune connexion après réception ou chargement des données chimiques. Le SVG reste la source graphique de référence ; seuls des Bitmaps temporaires, générés localement, sont autorisés pour l'affichage WinForms. Aucun PNG ne doit être téléchargé depuis PubChem ni stocké dans le modèle.

### V0.1.7.1 — Validation des dépendances

- [ ] Examiner les fichiers réellement présents, les conventions et les fonctionnalités existantes avant modification.
- [ ] Conserver `net10.0-windows`, WinForms et cibler x64 (`PlatformTarget=x64`) pour les DLL natives de RDKit.
- [ ] Vérifier puis fixer les versions compatibles de `RDKit2DotNetStandard` (version candidate : 1.0.42) et `Svg` (SVG.NET, version candidate : 3.4.8).
- [ ] Vérifier les signatures C# réellement exposées par le wrapper `GraphMolWrap`, notamment les méthodes de lecture du SMILES, calcul de coordonnées 2D, dessin SVG, palette monochrome et alignement contraint.
- [ ] Réaliser un test minimal SMILES → SVG et un test de chargement des DLL natives Windows x64. Vérifier leur présence à la compilation et à la publication.
- [ ] Si une API nécessaire manque, documenter la limitation et proposer une alternative C# compatible sans inventer de méthode ni réintroduire de téléchargement PNG. Ne pas modifier tout le pipeline avant d'avoir validé la faisabilité du moteur.
- [ ] Ne pas imposer un environnement Python ou un changement de technologie sans validation utilisateur.

### V0.1.7.2 — Données chimiques et architecture

- [ ] Adapter `Models/Molecule.cs` : conserver le CID, le nom et les informations de correspondance (`MatchCount`, `IsAmbiguous`), ajouter les propriétés chimiques utiles et `string? SvgContent` ; retirer les données PNG, Image ou Bitmap du modèle après intégration du nouveau pipeline.
- [ ] Adapter `Services/PubChemService.cs` pour récupérer les propriétés chimiques à partir du CID, notamment le SMILES complet incluant la stéréochimie et les isotopes (champ PubChem `SMILES`, à distinguer de `ConnectivitySMILES`).
- [ ] Conserver les requêtes HTTPS asynchrones, la gestion d'erreurs, l'annulation, les avertissements d'ambiguïté et l'indépendance des deux recherches.
- [ ] Créer `Services/MoleculeSvgService.cs` : génération du SVG à partir d'un SMILES ou de données MOL, sans dépendance à l'interface WinForms.
- [ ] Créer `Services/MoleculeAlignmentService.cs` : détection des squelettes communs et orientation des coordonnées atomiques.
- [ ] Ajouter `Resources/Templates/` pour les modèles de référence MOL disposant de coordonnées 2D.

Flux cible : nom → PubChem → CID + SMILES complet → RDKit → alignement éventuel → SVG → affichage WinForms ou export SVG.

### V0.1.7.3 — Génération SVG monochrome

- [ ] Générer la structure avec RDKit via le wrapper C# (équivalents vérifiés de `RWMol.MolFromSmiles`, `compute2DCoords`, `MolDraw2DSVG` et finalisation du dessin).
- [ ] Utiliser une palette entièrement noire pour les atomes et les liaisons, sans couleurs d'hétéroatomes ; privilégier la méthode équivalente à `useBWAtomPalette()`.
- [ ] Produire un SVG à fond transparent (`clearBackground = false` lorsque disponible). Le fond du contrôle WinForms reste blanc.
- [ ] Paramètres de départ du rendu : `bondLineWidth = 2.0`, `multipleBondOffset = 0.18`, `minFontSize = 14`, sous réserve des types et options réellement exposés. Les ajuster si nécessaire pour éviter les collisions ou le rognage des symboles.
- [ ] Conserver les charges, isotopes, stéréochimie, liaisons multiples et labels chimiques ; ne pas modifier la molécule pour améliorer son apparence.
- [ ] Assurer des marges suffisantes et des proportions cohérentes. Le SVG doit contenir uniquement des éléments vectoriels, sans image raster incorporée.

### V0.1.7.4 — Orientation et comparaison

- [ ] Commencer avec un modèle de référence `Resources/Templates/Benzodiazepine14.mol` destiné aux 1,4-benzodiazépines classiques compatibles.
- [ ] Orienter le benzène fusionné à gauche, le cycle diazépine à droite et, lorsqu'il est présent et compatible, le substituant phényle en position 5 vers le bas, comme dans la représentation classique du diazépam.
- [ ] Détecter les correspondances par sous-structure, sélectionner une correspondance déterministe et aligner les coordonnées 2D des atomes communs au modèle.
- [ ] Si le wrapper expose une fonction d'alignement contraint équivalente à `generateDepictionMatching2DStructure`, l'utiliser ; sinon étudier un alignement explicite des coordonnées atomiques compatible avec le wrapper. Ne jamais pivoter les symboles d'une image raster ni inverser la stéréochimie.
- [ ] En absence de correspondance ou d'alignement fiable, générer une représentation RDKit standard et ne pas prétendre qu'un modèle a été appliqué.
- [ ] Harmoniser la longueur affichée des liaisons entre les deux panneaux : employer une échelle commune (en tenant compte de leurs dimensions et de la place nécessaire aux deux structures), sans déformer le dessin ni rogner les atomes.
- [ ] Préparer un mécanisme extensible pour de futurs modèles (1,5-benzodiazépines, triazolobenzodiazépines, imidazobenzodiazépines et thiénodiazépines). Leur implémentation reste hors périmètre immédiat.

### V0.1.7.5 — Affichage WinForms et export

- [ ] Adapter `Controls/MoleculeViewer.cs` pour lire le SVG généré localement via SVG.NET (`SvgDocument`) et le rasteriser uniquement en mémoire, à la taille utile du contrôle.
- [ ] Préserver le ratio initial et la netteté du dessin à différents niveaux DPI ; ne pas étirer les images.
- [ ] Mettre en place une temporisation de redimensionnement d'environ 150 ms, en réutilisant le SVG/document analysé ; ne pas recalculer la chimie à chaque Resize.
- [ ] Régénérer le Bitmap seulement en cas de changement de taille ou de contenu ; remplacer l'image sur le thread UI et disposer l'ancienne image après son retrait du contrôle. Libérer les ressources GDI+, les objets natifs RDKit et les timers lors de la fermeture.
- [ ] Exécuter les calculs potentiellement coûteux en dehors du thread UI, prévenir les résultats obsolètes lors de recherches successives et conserver l'indépendance des deux panneaux.
- [ ] Exposer `ExportToSvg(string filePath)` et ajouter un bouton d'export par panneau (ou un menu équivalent permettant de choisir la molécule) avec SaveFileDialog. Désactiver l'export si aucune structure n'est affichée.
- [ ] Écrire le SVG original en UTF-8, sans conversion raster ; les fichiers doivent être utilisables dans Inkscape.
- [ ] Préserver la compatibilité avec le Designer WinForms, les recherches existantes et les messages d'erreur.

### V0.1.7.6 — Tests de validation

- [ ] Vérifier la compilation et le chargement des DLL sur .NET 10 Windows x64.
- [ ] Tester au minimum le diazépam, nordazépam, oxazépam, lorazépam et temazépam pour l'orientation des squelettes compatibles.
- [ ] Tester également la caféine et l'aspirine pour vérifier le rendu standard sans modèle.
- [ ] Tester une molécule avec stéréochimie spécifiée (et une paire d'énantiomères) et vérifier que l'identité chimique est préservée avant/après alignement.
- [ ] Vérifier la validité XML des SVG, l'absence de raster incorporé, le fond transparent et les traits/labels noirs.
- [ ] Vérifier visuellement le modèle de référence et la direction des cycles ; ne pas accepter une simple rotation arbitraire du dessin.
- [ ] Vérifier l'échelle commune, la lisibilité et l'absence de déformation ou de rognage dans les deux panneaux.
- [ ] Tester un SMILES invalide, une erreur réseau et un échec natif ; afficher une erreur exploitable et conserver l'ancienne structure si possible.
- [ ] Tester les recherches simultanées, le redimensionnement, la fermeture et les recherches répétées sans fuite de ressources.
- [ ] Exporter un SVG par panneau et vérifier son ouverture dans Inkscape.
- [ ] Vérifier qu'aucune requête PNG PubChem ni stockage PNG ne subsiste dans le nouveau pipeline.
- [ ] Distinguer les tests automatisés/compilation possibles dans Codex Cloud des tests graphiques et natifs à exécuter sur Windows ; ne cocher que les validations réellement effectuées.

Critère global : deux structures 2D générées localement, en SVG monochrome, exportables et visuellement comparables, avec orientation conventionnelle des 1,4-benzodiazépines compatibles et un rendu standard fiable pour les autres molécules. La V0.1.7 ne comprend ni superposition, ni calcul de similarité, ni modification chimique.

Documentation technique :
- https://www.nuget.org/packages/RDKit2DotNetStandard
- https://www.nuget.org/packages/Svg
- https://www.rdkit.org/docs/source/rdkit.Chem.rdDepictor.html
- https://www.rdkit.org/docs/source/rdkit.Chem.Draw.rdMolDraw2D.html
- https://pubchem.ncbi.nlm.nih.gov/docs/pug-rest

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
