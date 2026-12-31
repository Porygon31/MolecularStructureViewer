# MolecularStructureViewer — Plan de développement

## Objectif

Créer une application Windows en C# et WinForms capable de rechercher plusieurs molécules par leur nom et d'afficher leurs formules topologiques 2D côte à côte. La V0.1.7 privilégie les SVG originaux de Wikipédia anglophone et peut afficher le PNG original de Wikimedia en secours. La génération locale RDKit et le mode hybride sont prévus pour la V0.2.

La V0.1 est limitée à la visualisation comparative. Les fonctionnalités d'analyse chimique, de similarité et de 3D sont hors périmètre pour l'instant.

## Environnement

- C# / .NET 10 (net10.0-windows).
- Windows Forms, Visual Studio 2026, Windows 10/11.
- Interface utilisateur en français ; noms des classes et méthodes en anglais.
- API Wikipédia EN / MediaWiki pour la V0.1.7 ; API PubChem PUG REST pour l'implémentation initiale et les données chimiques de la future V0.2 ; requêtes HTTPS, HttpClient et System.Text.Json.
- Dépôt Git : https://github.com/Porygon31/MolecularStructureViewer.git

## Architecture initiale (V0.1.1 à V0.1.5)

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

- [x] Champ vide : demander une saisie valide.
- [x] Molécule introuvable (HTTP 404 ou aucun CID) : message explicite.
- [x] Plusieurs résultats : avertissement et indication du CID affiché.
- [x] Échec réseau, délai d'attente, serveur indisponible ou surcharge : message adapté.
- [x] PNG invalide : conserver l'ancienne image et afficher l'erreur.
- [x] Annuler les opérations en cours à la fermeture et éviter les mises à jour de contrôles disposés.
- [x] Distinguer le nom recherché du nom de la structure effectivement affichée, surtout en cas d'échec.

Validation : un échec de recherche ne fait pas planter l'application et laisse l'autre panneau intact.

Les essais WinForms avec réponses simulées ont couvert la saisie vide, l'ambiguïté, l'absence de CID, les réponses HTTP 404, 429, 500, 503 et 504, la coupure réseau, l'expiration des deux types de requête et les images invalides. La fermeture avec deux recherches en cours a annulé la résolution du CID et le téléchargement du PNG. Lors d'un essai réel, une recherche introuvable a laissé le diazépam (CID 3016) et la caféine (CID 2519) affichés.

Chaque panneau indique la recherche soumise juste avant la plus récente. Le nom de la requête en cours ou en échec figure dans son message d'état.

## V0.1.7 — Structures moléculaires SVG de Wikipédia (anglais)

### Objectif et périmètre

Remplacer l'affichage des PNG téléchargés depuis PubChem par les formules topologiques 2D vectorielles originales de Wikipédia anglophone, généralement dessinées selon des conventions de publication scientifique. L'objectif visuel reste une structure noire sur fond blanc, lisible et orientée comme les illustrations classiques (notamment les benzodiazépines).

La V0.1.7 utilise exclusivement Wikipédia en anglais pour les représentations moléculaires. RDKit, la génération locale de structures à partir du SMILES, l'alignement automatique et le mode hybride sont reportés à la V0.2. Il ne faut pas installer RDKit, imposer x64 à cause de RDKit ni introduire Python pour cette version. La bibliothèque `Svg` (SVG.NET) sert uniquement au rendu des SVG.

Les étapes V0.1.1 à V0.1.5 conservent leur historique et leurs validations : leurs mentions du PNG décrivent l'ancien pipeline. À partir de la V0.1.7, aucun téléchargement PNG PubChem ne doit intervenir dans le parcours de visualisation. Conserver le code historique de PubChem qui reste utile, sans régression ni suppression injustifiée ; il ne sert pas de secours pour les images dans cette version.

Le SVG original est la source de référence. En l'absence de SVG confirmé, le PNG original associé à l'infobox peut servir à l'affichage après vérification sur Wikimedia. Les deux formats sont rendus en mémoire dans WinForms. L'export SVG est réservé aux fichiers vectoriels validés.

### V0.1.7.1 — Vérification de l'API et des images

- [x] Examiner le projet réel et les fonctionnalités existantes. Conserver les deux panneaux indépendants et les conventions WinForms/.NET 10.
- [x] Tester l'API Page Summary de Wikipédia anglophone pour les molécules de référence. Aucun recours à Wikipédia francophone ni identifiant Wikidata requis.
- [x] Vérifier le champ `originalimage.source` et suivre les redirections d'articles de manière contrôlée.
- [x] Vérifier que l'URL pointe réellement vers un SVG original de Wikimedia (et non vers une miniature PNG, un modèle 3D ou une photographie).
- [x] Si Page Summary ne fournit pas le SVG recherché, étudier l'API MediaWiki Action de Wikipédia EN (`prop=pageimages` et, si nécessaire, `prop=images` et `imageinfo`) pour obtenir un fichier vectoriel correspondant. Ce repli reste intégralement Wikimedia : il ne constitue pas le mode hybride de la V0.2.
- [x] Vérifier puis fixer une version compatible de `Svg` (SVG.NET) pour .NET 10 Windows, et réaliser un test minimal de rendu d'un SVG local.

Exemples de requêtes :

```http
GET https://en.wikipedia.org/api/rest_v1/page/summary/Diazepam
GET https://en.wikipedia.org/api/rest_v1/page/summary/Caffeine
GET https://en.wikipedia.org/w/api.php?action=query&titles=Diazepam&prop=pageimages&piprop=name%7Coriginal&redirects=1&format=json&formatversion=2
```

Ces endpoints sont des exemples à vérifier réellement. La présence de `originalimage` ne garantit ni un SVG, ni une formule topologique correcte, ni une orientation donnée.

Sondage des huit titres de référence sur Wikipédia EN. Le champ `originalimage.source` renvoyait des miniatures PNG ou, pour l'aspirine, une photo JPEG. La confirmation dans l'infobox et les métadonnées `imageinfo` permet de sélectionner le fichier original, notamment `Aspirin-skeletal.svg`. Le rendu d'un SVG local a été vérifié sur Windows avec SVG.NET 3.4.8.

### V0.1.7.2 — Service Wikipédia

- [x] Créer `Services/WikipediaService.cs` ; réutiliser un HttpClient, des requêtes asynchrones HTTPS, CancellationToken, des délais d'attente et un User-Agent explicite identifiant l'application avec un moyen de contact (par exemple le lien du dépôt).
- [x] Rechercher par titre anglais fourni par l'utilisateur (ex. Diazepam, Caffeine, Oxazepam). Nettoyer les espaces et appliquer `Uri.EscapeDataString()` même avec les noms anglais. L'interface reste en français.
- [x] Gérer les titres redirigés, les homonymes, les pages de désambiguïsation, les articles absents et les images absentes. Ne pas assimiler automatiquement une page quelconque à une molécule.
- [x] Proposer jusqu'à cinq titres distincts de Wikipédia EN en cas de recherche infructueuse. Suivre les redirections, respecter le classement de Wikipédia et retenir les articles avec une infobox chimique.
- [x] Récupérer l'URL du fichier original, son nom, sa page de provenance et les informations de licence/auteur nécessaires à l'attribution (via `imageinfo` lorsque nécessaire).
- [x] Privilégier le SVG de formule topologique 2D désigné par l'infobox chimique de l'article. Utiliser le rôle de l'image dans l'infobox et les métadonnées Wikimedia pour sélectionner une illustration, en conservant les indications sur les sels et stéréoisomères présentes dans le dessin original.
- [x] Ne pas afficher comme structure confirmée une image dont l'identité ou la nature est incertaine. Chercher un PNG d'origine Wikimedia confirmé si aucun SVG adéquat n'est disponible. Si les deux formats échouent, afficher un message explicite et conserver l'ancien résultat. Le parcours utilise les sources Wikipédia et Wikimedia.
- [x] Respecter les limites de requêtes et les conditions de réutilisation de Wikimedia.

Le parcours courant résout le titre de l'article et lit l'infobox avec l'API Action de Wikipédia. L'application essaie en premier le SVG du champ principal de l'infobox, puis les autres SVG associés à celle-ci. Une illustration secondaire ou un PNG doit être décrit comme une formule topologique. Un SVG principal peut être retenu avec une description absente ou succincte. Les métadonnées qui désignent une photo ou un modèle 3D écartent le fichier.

L'infobox peut commencer sur la même ligne qu'un autre modèle ou qu'un commentaire. Ses champs image sont lus à la profondeur du modèle, avec prise en charge des variantes indexées gauche et droite. La référence à un modèle 3D dans la description d'une formule 2D peut désigner une autre illustration.

Si la recherche exacte ne trouve aucun article, le service peut reprendre une suggestion Wikipédia dont seule la casse diffère du nom saisi. Le titre retrouvé passe ensuite par le même contrôle des redirections et de la désambiguïsation.

Pour un article introuvable, ambigu ou sans formule confirmée, le service interroge `generator=prefixsearch` avec les redirections et les modèles d'infobox. Il retient les cinq premiers titres chimiques distincts dans l'ordre de pertinence de Wikipédia, ou moins si nécessaire. L'utilisateur choisit le titre avant que l'application vérifie et charge son illustration.

### V0.1.7.3 — Modèle et validation du SVG

- [x] Adapter `Models/Molecule.cs` avec `string? SvgContent`, le titre anglais résolu et les métadonnées de provenance (URL de l'article, URL du fichier, auteur/licence/attribution si disponibles). Conserver les métadonnées existantes utiles, sans exiger un CID pour une recherche Wikipédia.
- [x] Conserver les octets du PNG de secours dans le champ `StructureImage` du modèle et réserver les Bitmaps à l'affichage.
- [x] Télécharger les originaux SVG ou PNG depuis les domaines Wikimedia autorisés, y compris après redirection. Vérifier le type de contenu et valider le SVG ou le PNG selon son format.
- [x] Limiter la taille des téléchargements et utiliser un traitement XML sûr. Ignorer les déclarations DTD sans développer leurs entités ni résoudre de ressources externes. Refuser les scripts, les références externes et les événements actifs. Réserver le rendu vectoriel aux SVG composés de tracés autorisés.
- [x] Privilégier les formules topologiques monochromes et conserver les orientations originales. Ne pas recolorer, pivoter arbitrairement, redessiner ou modifier les éléments chimiques. Signaler une représentation non conforme au style souhaité au lieu de promettre que toutes les images Wikipédia sont en noir et blanc.
- [x] Conserver le SVG original validé comme source exportable, ainsi que son attribution. Ne pas modifier son viewBox, ses tracés ou ses labels chimiques.

Flux cible : nom anglais → Wikipédia EN → métadonnées Wikimedia → SVG original validé ou PNG de secours → affichage WinForms. Un SVG validé peut aussi être exporté.

Le flunitrazolam et l'alprazolam ont été affichés dans les deux panneaux puis exportés avec leur attribution. La déclaration DTD de l'alprazolam est ignorée à la lecture et retirée de l'export. Les SVG en ISO-8859-1 sont exportés en UTF-8 avec la déclaration XML correspondante.

Les essais sous Windows ont confirmé l'affichage de `6-monoacetylmorphine2DCSD.svg`, dont la fiche Wikimedia est dépourvue de description, et de `Methadone enantiomers labelled.svg`, qui présente les deux énantiomères. L'export de la méthadone conserve les 66 tracés, les deux libellés et la notice d'attribution. Les essais simulés ont aussi couvert les noms sans rapport avec le titre de l'article et la sélection d'une autre illustration lorsque le premier SVG est inutilisable.

Les feuilles de style internes peuvent cibler des classes ou des types d'éléments simples avec des propriétés de tracé et de texte. Les motifs, marqueurs, découpes et instances de symboles ou de texte peuvent référencer des éléments du même SVG, avec contrôle du type des cibles, des cycles et du coût d'expansion. Les métadonnées passives usuelles des éditeurs sont préservées à l'export.

Si le SVG de l'infobox intègre une image, le service peut essayer le fichier Wikimedia qui porte exactement le titre de l'article. Ce fichier doit satisfaire aux mêmes contrôles de provenance, de description, de licence et de contenu vectoriel. Les découpes SVG peuvent référencer une définition locale composée de formes simples. Pour Isopropylphenidate, WinForms a affiché le dessin vectoriel de remplacement et l'a exporté avec ses 38 tracés, ses 10 découpes et la notice d'attribution.

Un conteneur SVG simple qui contient un seul PNG intégré peut fournir un dernier recours pour l'affichage. Le PNG extrait est vérifié puis affiché avec le lien vers le fichier Wikimedia d'origine. Le mode PNG désactive l'export SVG. Les métadonnées passives BKChem sont préservées lorsque le fichier contient un dessin vectoriel valide.

### V0.1.7.4 — Affichage WinForms et export

- [x] Adapter `Controls/MoleculeViewer.cs` pour afficher le SVG via SVG.NET (`SvgDocument`) et le rasteriser uniquement en mémoire à la taille utile du contrôle.
- [x] Afficher sur fond blanc, préserver les proportions, la lisibilité des liaisons et des labels, et conserver l'orientation d'origine sans rotation automatique.
- [x] Réutiliser le SVG chargé, régénérer le Bitmap uniquement lorsque la taille utile ou le contenu change, avec une temporisation de redimensionnement d'environ 150 ms si nécessaire.
- [x] Libérer correctement l'ancien Bitmap et les ressources GDI+ ; prévenir les résultats obsolètes, respecter le thread UI et annuler les opérations à la fermeture.
- [x] Conserver la recherche indépendante des deux panneaux, les états de chargement, la touche Entrée et les messages d'erreur.
- [x] Ajouter une commande **Aide** dans la barre d'outils pour expliquer la recherche par nom anglais, les formats d'image et l'export.
- [x] Ajouter **Aide → Log** pour afficher les recherches des deux panneaux pendant la session, avec l'heure, l'état et un texte rouge en cas d'échec.
- [x] Ouvrir les suggestions dans une fenêtre indépendante et relancer le titre choisi dans le panneau d'origine. Vérifier la fermeture, les recherches simultanées et le journal.
- [x] Ajouter des panneaux `MoleculeViewer` depuis la barre d'outils.
- [x] Répartir les panneaux dans une grille qui adapte ses colonnes à la largeur et défile verticalement si nécessaire.
- [x] Partager le service Wikipédia, identifier chaque panneau dans le journal et annuler ses opérations à sa fermeture. Vérifier les suggestions, les exports et la conservation des autres structures.
- [x] Ajouter le bouton **Historique** : 10 dernières molécules affichées, avec miniature et date, conservées dans `%LOCALAPPDATA%\MolecularStructureViewer\history.json`. Un clic ouvre la molécule dans le premier panneau vide, sinon dans le dernier panneau utilisé.
- [x] Créer le projet `MolecularStructureViewer.Tests` (MSTest) pour l'historique, les miniatures et le menu, avec des réponses Wikipédia simulées.
- [x] Refaire l'interface en « Table lumineuse » : fenêtre sombre, structures seules éclairées, historique toujours visible à gauche, outils sous chaque plaque. Remplacer la barre d'outils et le menu Historique par cette colonne.
- [x] Afficher une croix sur chaque panneau à partir de trois et en garder toujours au moins deux. Déplacer un panneau en faisant glisser son titre, ou avec Alt+← et Alt+→.
- [x] Indiquer pour chaque structure la provenance Wikipédia/Wikimedia, avec accès aux informations de fichier et de licence.
- [x] Ajouter `ExportToSvg(string filePath)` et un bouton d'export SVG par panneau ou une commande équivalente avec SaveFileDialog. Activer l'export lorsque le panneau affiche un SVG validé.
- [x] Exporter le SVG original validé en UTF-8 sans conversion raster, en préservant les métadonnées présentes et en fournissant l'attribution requise (par exemple notice jointe lorsque nécessaire). Vérifier son ouverture dans Inkscape.
- [x] Préserver le Designer WinForms. Une échelle chimique commune (longueur des liaisons entre dessins de sources différentes) et l'alignement automatique ne sont pas garantis par les SVG Wikipédia ; les reporter à la V0.2.

Sous Windows, le diazépam et l'aspirine ont été affichés simultanément, puis exportés avec leur notice d'attribution. Le lorazépam a aussi été affiché et exporté. Les trois exports ont été ouverts dans Inkscape 1.4.4 et les objets vectoriels ont été retrouvés. Des essais simulés ont confirmé le refus des redirections externes, la régénération des bitmaps au redimensionnement, l'annulation à la fermeture et la conservation des deux images après échec. Le concepteur Visual Studio a affiché les deux panneaux et leurs commandes SVG.

Le titre de chaque panneau reprend le nom de la structure affichée. Un échec conserve le titre et l'image précédents.

La commande **Ajouter un emplacement** crée un panneau et place le curseur dans son champ de recherche. Les lettres restent attribuées pendant la session, même après fermeture. Tout panneau peut être fermé tant qu'il en reste au moins deux.

Un essai WinForms en direct avec Wikipédia a affiché simultanément `caffeine`, `aspirin` et `diazepam`. Le quatrième panneau a affiché le PNG de `methoxyqualone` et sa fermeture a conservé les trois SVG. Les essais simulés ont couvert le redimensionnement de 640 × 420 à 1 600 × 860, le défilement avec 25 panneaux ouverts, le passage de Z à AA et le retour aux deux panneaux permanents. Ils ont aussi vérifié l'export SVG avec attribution, la fermeture pendant une recherche ou le chargement des suggestions et le statut d'annulation dans le journal.

L'historique a été essayé avec Wikipédia en direct sur dix molécules et une recherche introuvable, qui n'y est pas entrée. Les flèches, Entrée et Échap ont été vérifiées dans le menu. Après une relance avec le même fichier, deux choix dans le menu ont rempli A puis B. Le rendu à 150 % a été contrôlé sur une image simulée, pas sur un écran réglé à cette échelle.

La « Table lumineuse » a été essayée avec Wikipédia en direct sur neuf molécules, une recherche introuvable, puis trois et quatre panneaux. Le choix au clavier dans la colonne, les suggestions, le journal et F1 ont été vérifiés, ainsi que la taille minimale de 920 × 420. La taille du texte à 150 % et les couleurs de contraste élevé ont été simulées, pas essayées avec les réglages de Windows.

Le mode d'emploi s'ouvre depuis **Aide** et avec **F1** depuis chacun des champs de recherche. Les deux panneaux restent visibles à la taille minimale de la fenêtre.

Le journal reste accessible pendant les recherches et conserve les entrées si sa fenêtre est fermée puis rouverte. Un essai WinForms avec des réponses Wikimedia simulées a confirmé l'ordre des recherches simultanées, le marquage en rouge d'un échec réseau et d'un échec de décodage PNG, ainsi que la conservation de la dernière structure après l'erreur.

Dans WinForms avec Wikipédia en direct, `Methiodone` a chargé directement le SVG d'`IC-26`. La saisie `methiodon` a proposé cinq titres avec `IC-26` en tête. La validation par Entrée a affiché sa structure dans le panneau d'origine et ajouté une recherche au journal. La saisie `diazpeam` a proposé `Diazepam`. Les essais simulés ont couvert deux fenêtres simultanées, l'annulation, une liste vide et l'indisponibilité des suggestions.

L'essai WinForms avec Methoxyqualone a affiché le PNG original de Wikimedia (1 100 × 717) avec le lien de provenance. Le bouton d'export est devenu indisponible pour le PNG. Après une recherche introuvable, le PNG est resté affiché et le chargement d'Isopropylphenidate a réactivé l'export SVG. La caféine est restée en place dans le second panneau.

### V0.1.7.5 — Tests et validation

- [ ] Compiler le projet, vérifier le Designer et tester sous Windows.
- [ ] Tester les recherches en anglais : diazepam, nordazepam, oxazepam, lorazepam, temazepam, alprazolam, caffeine et aspirin ; consigner pour chaque résultat le fichier réellement retourné, le type de média et la conformité visuelle.
- [ ] Vérifier que les structures classiques disponibles sont bien des SVG 2D correspondant aux molécules, en noir et blanc lorsque disponible, et que leur orientation originale est conservée ; signaler les exceptions.
- [ ] Tester les espaces, redirections, homonymes, pages absentes, fichiers PNG, modèles 3D, SVG invalide ou dangereux, erreurs réseau et délais d'attente.
- [ ] Vérifier la conservation du dernier résultat en cas d'échec et l'indépendance des recherches simultanées.
- [ ] Vérifier le redimensionnement, les proportions, le DPI et la libération des ressources graphiques.
- [ ] Exporter les deux structures et vérifier dans Inkscape leur contenu vectoriel et leur attribution.
- [ ] Vérifier la priorité des SVG et le repli limité aux PNG d'origine Wikimedia confirmés. Vérifier que le parcours V0.1.7 utilise les sources Wikipédia et Wikimedia.
- [ ] Documenter les tests réellement exécutés ; distinguer la compilation/tests automatisés possibles dans Codex Cloud de la validation graphique à effectuer sous Windows.

Une campagne ciblée sous Windows sur 200 molécules psychoactives a confirmé 180 affichages avec export SVG et 2 affichages PNG. Les 18 échecs recensés concernent la reconnaissance de certaines infobox, la validation des SVG, un SVG contenant une image raster et une description de fichier qui mentionne un autre dessin en 3D. La conservation de l'état des panneaux a été vérifiée sur les 200 entrées.

Après correction, les 18 cas ont été affichés et exportés en SVG. Le même corpus de 200 noms a donné 198 SVG et 2 PNG. Le corpus étendu, constitué des 200 noms d'origine et de 200 nouveaux noms, a donné 387 SVG, 8 PNG et 5 échecs. Deux des cinq recherches ont abouti lors d'un contrôle complémentaire avec la capitalisation exacte des titres Wikipédia. Les exports SVG, le bouton d'export des PNG et la conservation de l'état des panneaux ont été vérifiés dans les deux campagnes.

Les cinq échecs du corpus étendu ont ensuite été rejoués dans WinForms avec les saisies initiales. Les deux titres sensibles à la casse et Nabitan ont été affichés et exportés en SVG. Trefentanil et Spiradoline ont été affichés en PNG avec leur source Wikimedia. Les essais ont également confirmé la priorité du SVG de remplacement pour Isopropylphenidate et Lemborexant.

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

Zoom et déplacement, formule brute, masse molaire, SMILES/InChI, export PNG, superposition, différences structurelles, groupes fonctionnels, similarité de Tanimoto, représentation interactive 3D.

Ces fonctionnalités feront l'objet d'une roadmap distincte après validation de la V0.1, à l'exception des éléments explicitement intégrés à la V0.2 ci-dessus.
