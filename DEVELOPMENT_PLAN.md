# MolecularStructureViewer — Plan de développement

## Objectif

Créer une application Windows en C# et WinForms capable de rechercher deux molécules par leur nom et d'afficher leurs formules topologiques 2D côte à côte. La V0.1.7 utilise les SVG originaux de Wikipédia anglophone ; la génération locale RDKit et le mode hybride sont prévus pour la V0.2.

La V0.1 est limitée à la visualisation comparative. Les fonctionnalités d'analyse chimique, de similarité, de 3D, d'historique et de stockage sont hors périmètre pour l'instant.

## Environnement

- C# / .NET 10 (net10.0-windows).
- Windows Forms, Visual Studio 2026, Windows 10/11.
- Interface utilisateur en français ; noms des classes et méthodes en anglais.
- API Wikipédia EN / MediaWiki pour la V0.1.7 ; API PubChem PUG REST pour l'implémentation initiale et les données chimiques de la future V0.2 ; requêtes HTTPS, HttpClient et System.Text.Json.
- Dépôt Git : https://github.com/Porygon31/MolecularStructureViewer.git

## Architecture initiale (V0.1.1 à V0.1.6)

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

## V0.1.7 — Structures moléculaires SVG de Wikipédia (anglais)

### Objectif et périmètre

Remplacer l'affichage des PNG téléchargés depuis PubChem par les formules topologiques 2D vectorielles originales de Wikipédia anglophone, généralement dessinées selon des conventions de publication scientifique. L'objectif visuel reste une structure noire sur fond blanc, lisible et orientée comme les illustrations classiques (notamment les benzodiazépines).

La V0.1.7 utilise exclusivement Wikipédia en anglais pour les représentations moléculaires. RDKit, la génération locale de structures à partir du SMILES, l'alignement automatique et le mode hybride sont reportés à la V0.2. Il ne faut pas installer RDKit, imposer x64 à cause de RDKit ni introduire Python pour cette version. La bibliothèque `Svg` (SVG.NET) sert uniquement au rendu des SVG.

Les étapes V0.1.1 à V0.1.6 conservent leur historique et leurs validations : leurs mentions du PNG décrivent l'ancien pipeline. À partir de la V0.1.7, aucun téléchargement PNG PubChem ne doit intervenir dans le parcours de visualisation. Conserver le code historique de PubChem qui reste utile, sans régression ni suppression injustifiée ; il ne sert pas de secours pour les images dans cette version.

Le SVG original est la source de référence. Seuls des Bitmaps temporaires générés en mémoire pour WinForms sont autorisés ; pas de conversion PNG persistante, ni d'image raster téléchargée comme substitut.

### V0.1.7.1 — Vérification de l'API et des images

- [ ] Examiner le projet réel et les fonctionnalités existantes. Conserver les deux panneaux indépendants et les conventions WinForms/.NET 10.
- [ ] Tester l'API Page Summary de Wikipédia anglophone pour les molécules de référence. Aucun recours à Wikipédia francophone ni identifiant Wikidata requis.
- [ ] Vérifier le champ `originalimage.source` et suivre les redirections d'articles de manière contrôlée.
- [ ] Vérifier que l'URL pointe réellement vers un SVG original de Wikimedia (et non vers une miniature PNG, un modèle 3D ou une photographie).
- [ ] Si Page Summary ne fournit pas le SVG recherché, étudier l'API MediaWiki Action de Wikipédia EN (`prop=pageimages` et, si nécessaire, `prop=images` et `imageinfo`) pour obtenir un fichier vectoriel correspondant. Ce repli reste intégralement Wikimedia : il ne constitue pas le mode hybride de la V0.2.
- [ ] Vérifier puis fixer une version compatible de `Svg` (SVG.NET) pour .NET 10 Windows, et réaliser un test minimal de rendu d'un SVG local.

Exemples de requêtes :

```http
GET https://en.wikipedia.org/api/rest_v1/page/summary/Diazepam
GET https://en.wikipedia.org/api/rest_v1/page/summary/Caffeine
GET https://en.wikipedia.org/w/api.php?action=query&titles=Diazepam&prop=pageimages&piprop=name%7Coriginal&redirects=1&format=json&formatversion=2
```

Ces endpoints sont des exemples à vérifier réellement. La présence de `originalimage` ne garantit ni un SVG, ni une formule topologique correcte, ni une orientation donnée.

### V0.1.7.2 — Service Wikipédia

- [ ] Créer `Services/WikipediaService.cs` ; réutiliser un HttpClient, des requêtes asynchrones HTTPS, CancellationToken, des délais d'attente et un User-Agent explicite identifiant l'application avec un moyen de contact (par exemple le lien du dépôt).
- [ ] Rechercher par titre anglais fourni par l'utilisateur (ex. Diazepam, Caffeine, Oxazepam). Nettoyer les espaces et appliquer `Uri.EscapeDataString()` même avec les noms anglais. L'interface reste en français.
- [ ] Gérer les titres redirigés, les homonymes, les pages de désambiguïsation, les articles absents et les images absentes. Ne pas assimiler automatiquement une page quelconque à une molécule.
- [ ] Récupérer l'URL du fichier original, son nom, sa page de provenance et les informations de licence/auteur nécessaires à l'attribution (via `imageinfo` lorsque nécessaire).
- [ ] Privilégier un SVG de formule topologique 2D correspondant exactement à l'identité de la molécule (sels, stéréoisomères et noms proches inclus). Utiliser le contexte de l'article, les légendes et métadonnées du fichier ; le seul suffixe .svg ou le nom du fichier ne suffit pas à garantir la justesse chimique.
- [ ] Ne pas afficher comme structure confirmée une image dont l'identité ou la nature est incertaine. Si aucune formule topologique SVG adéquate n'est disponible, afficher un message explicite, conserver l'ancien résultat et ne pas basculer sur PubChem PNG ou RDKit.
- [ ] Respecter les limites de requêtes et les conditions de réutilisation de Wikimedia.

### V0.1.7.3 — Modèle et validation du SVG

- [ ] Adapter `Models/Molecule.cs` avec `string? SvgContent`, le titre anglais résolu et les métadonnées de provenance (URL de l'article, URL du fichier, auteur/licence/attribution si disponibles). Conserver les métadonnées existantes utiles, sans exiger un CID pour une recherche Wikipédia.
- [ ] Retirer le stockage PNG du nouveau parcours de visualisation ; ne pas stocker de Bitmap dans le modèle de données.
- [ ] Télécharger uniquement des SVG originaux provenant de domaines Wikimedia autorisés, y compris après redirection. Vérifier le type de contenu et la validité du document XML/SVG, pas seulement l'extension.
- [ ] Limiter la taille des téléchargements et utiliser un traitement XML sûr (DTD/entités externes et résolution de ressources externes désactivées). Refuser les scripts, références externes, événements actifs et SVG contenant des images raster incorporées ; ne pas exécuter de contenu distant.
- [ ] Privilégier les formules topologiques monochromes et conserver les orientations originales. Ne pas recolorer, pivoter arbitrairement, redessiner ou modifier les éléments chimiques. Signaler une représentation non conforme au style souhaité au lieu de promettre que toutes les images Wikipédia sont en noir et blanc.
- [ ] Conserver le SVG original validé comme source exportable, ainsi que son attribution. Ne pas modifier son viewBox, ses tracés ou ses labels chimiques.

Flux cible : nom anglais → Wikipédia EN → métadonnées/média Wikimedia → SVG original validé → affichage WinForms ou export SVG.

### V0.1.7.4 — Affichage WinForms et export

- [ ] Adapter `Controls/MoleculeViewer.cs` pour afficher le SVG via SVG.NET (`SvgDocument`) et le rasteriser uniquement en mémoire à la taille utile du contrôle.
- [ ] Afficher sur fond blanc, préserver les proportions, la lisibilité des liaisons et des labels, et conserver l'orientation d'origine sans rotation automatique.
- [ ] Réutiliser le SVG chargé, régénérer le Bitmap uniquement lorsque la taille utile ou le contenu change, avec une temporisation de redimensionnement d'environ 150 ms si nécessaire.
- [ ] Libérer correctement l'ancien Bitmap et les ressources GDI+ ; prévenir les résultats obsolètes, respecter le thread UI et annuler les opérations à la fermeture.
- [ ] Conserver la recherche indépendante des deux panneaux, les états de chargement, la touche Entrée et les messages d'erreur.
- [ ] Indiquer pour chaque structure la provenance Wikipédia/Wikimedia, avec accès aux informations de fichier et de licence.
- [ ] Ajouter `ExportToSvg(string filePath)` et un bouton d'export SVG par panneau ou une commande équivalente avec SaveFileDialog. Désactiver l'export sans structure valide.
- [ ] Exporter le SVG original validé en UTF-8 sans conversion raster, en préservant les métadonnées présentes et en fournissant l'attribution requise (par exemple notice jointe lorsque nécessaire). Vérifier son ouverture dans Inkscape.
- [ ] Préserver le Designer WinForms. Une échelle chimique commune (longueur des liaisons entre dessins de sources différentes) et l'alignement automatique ne sont pas garantis par les SVG Wikipédia ; les reporter à la V0.2.

### V0.1.7.5 — Tests et validation

- [ ] Compiler le projet, vérifier le Designer et tester sous Windows.
- [ ] Tester les recherches en anglais : diazepam, nordazepam, oxazepam, lorazepam, temazepam, alprazolam, caffeine et aspirin ; consigner pour chaque résultat le fichier réellement retourné, le type de média et la conformité visuelle.
- [ ] Vérifier que les structures classiques disponibles sont bien des SVG 2D correspondant aux molécules, en noir et blanc lorsque disponible, et que leur orientation originale est conservée ; signaler les exceptions.
- [ ] Tester les espaces, redirections, homonymes, pages absentes, fichiers PNG, modèles 3D, SVG invalide ou dangereux, erreurs réseau et délais d'attente.
- [ ] Vérifier la conservation du dernier résultat en cas d'échec et l'indépendance des recherches simultanées.
- [ ] Vérifier le redimensionnement, les proportions, le DPI et la libération des ressources graphiques.
- [ ] Exporter les deux structures et vérifier dans Inkscape leur contenu vectoriel et leur attribution.
- [ ] Vérifier qu'aucun téléchargement de PNG ni appel RDKit ne se produit dans le parcours V0.1.7.
- [ ] Documenter les tests réellement exécutés ; distinguer la compilation/tests automatisés possibles dans Codex Cloud de la validation graphique à effectuer sous Windows.

Critère global : deux formules topologiques 2D SVG originales de Wikipédia anglophone affichables côte à côte et exportables dans Inkscape. En l'absence de dessin approprié, expliquer l'indisponibilité plutôt que d'afficher un média incorrect. Aucune génération chimique locale ni bascule hybride dans cette version.

Documentation :
- https://www.mediawiki.org/wiki/Page_Content_Service
- https://www.mediawiki.org/wiki/Extension:PageImages
- https://www.mediawiki.org/wiki/API:Imageinfo
- https://www.mediawiki.org/wiki/Wikimedia_APIs/Access_policy
- https://www.nuget.org/packages/Svg

## V0.2 — Moteur hybride Wikipédia SVG + RDKit (prévu, hors périmètre V0.1.7)

Objectif : conserver les SVG originaux de Wikipédia EN et ajouter un moteur local de génération SVG en C# avec RDKit, alimenté par les données chimiques textuelles de PubChem. La V0.2 ne doit débuter qu'après validation de la V0.1.7 et demande explicite.

- [ ] Valider `RDKit2DotNetStandard`, les API réellement exposées et les DLL natives x64 sous .NET 10 Windows. Ne pas imposer Python ni un changement de technologie sans validation.
- [ ] Adapter `PubChemService.cs` pour récupérer le CID et le SMILES complet avec stéréochimie et isotopes, sans image PNG.
- [ ] Créer `MoleculeSvgService.cs` pour générer des formules topologiques SVG monochromes à fond transparent, avec style, police et épaisseur des liaisons harmonisés.
- [ ] Créer `MoleculeAlignmentService.cs` et `Resources/Templates/Benzodiazepine14.mol` pour aligner les 1,4-benzodiazépines compatibles : cycle benzénique à gauche, cycle diazépine à droite, substituant phényle vers le bas lorsqu'il est présent et compatible. Rendu RDKit standard en absence de modèle.
- [ ] Préserver la connectivité, les charges, isotopes et la stéréochimie. Préparer d'autres familles de modèles seulement après validation du premier.
- [ ] Ajouter un choix de source : Automatique (Wikipédia SVG valide en priorité, sinon RDKit), Wikipédia uniquement, RDKit uniquement. Afficher l'origine de chaque résultat.
- [ ] Harmoniser l'échelle des liaisons pour la comparaison lorsque les coordonnées atomiques ou une référence fiable sont disponibles ; préserver l'orientation originale des SVG Wikipédia.
- [ ] Tester la génération locale, le chargement des DLL natives sur Windows, la conformité des structures, les modes de source, les replis, l'orientation, l'échelle et l'export SVG. Signaler les limites de tout alignement automatique.
- [ ] Détailler la feuille de route V0.2 avant l'implémentation ; les fonctionnalités avancées de similarité, superposition et modification chimique restent hors périmètre tant qu'elles n'ont pas été demandées.

Documentation RDKit :
- https://www.nuget.org/packages/RDKit2DotNetStandard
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

Ces fonctionnalités feront l'objet d'une roadmap distincte après validation de la V0.1, à l'exception des éléments explicitement intégrés à la V0.2 ci-dessus.
