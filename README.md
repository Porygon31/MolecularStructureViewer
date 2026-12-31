# MolecularStructureViewer

MolecularStructureViewer est une application Windows en C# et WinForms pour comparer plusieurs structures moléculaires 2D côte à côte. Chaque panneau recherche une molécule dans Wikipédia en anglais et affiche une illustration originale de Wikimedia. Les dessins vectoriels peuvent être exportés avec leur attribution.

## Démarrage rapide

Installez le SDK .NET 10 pour Windows et prévoyez une connexion Internet pour restaurer les dépendances et effectuer les recherches. Avec Git et PowerShell, exécutez les commandes suivantes. [Télécharger le SDK .NET 10](https://dotnet.microsoft.com/fr-fr/download/dotnet/10.0)

```powershell
git clone https://github.com/Porygon31/MolecularStructureViewer.git
cd MolecularStructureViewer
dotnet run --project .\MolecularStructureViewer\MolecularStructureViewer.csproj
```

Avec Visual Studio 2026 et la charge de travail **Développement .NET Desktop**, ouvrez [MolecularStructureViewer.slnx](MolecularStructureViewer.slnx) et appuyez sur **F5**.

## Comparer et exporter des structures

Le programme s’ouvre avec deux panneaux, **Molécule A** et **Molécule B**. Cliquez sur **Ajouter un emplacement**, en bas à gauche, pour ouvrir un panneau supplémentaire et saisir directement un nom. La grille s’adapte à la largeur de la fenêtre et défile verticalement si nécessaire. À partir de trois panneaux, chacun a une croix **×** en haut à droite pour le fermer. Il en reste toujours au moins deux.

Pour rapprocher deux structures, faites glisser un panneau par son titre. Un trait jaune montre où il ira, les autres panneaux se décalent et **Échap** annule. Au clavier, **Alt+←** et **Alt+→** déplacent d’une place le panneau où se trouve le curseur.

La colonne **Historique**, à gauche, garde les 10 dernières molécules affichées, avec leur miniature et leur date. Un clic, ou les flèches puis **Entrée**, relance la recherche sur Wikipédia et nécessite donc une connexion. La molécule s’ouvre dans le premier panneau vide, sinon dans le dernier panneau utilisé. La ligne jaune en haut de la colonne annonce ce panneau, et un trait jaune le signale s’il contient déjà une structure. Les recherches en échec n’y figurent pas.

Le programme s’affiche toujours en sombre, quel que soit le thème de Windows. Si le contraste élevé est activé, il en reprend les couleurs.

L’historique est conservé après la fermeture du programme dans `%LOCALAPPDATA%\MolecularStructureViewer\history.json`. Pour le vider, fermez le programme et supprimez ce fichier.

Ouvrez **Aide → Mode d’emploi** ou appuyez sur **F1** pour retrouver les règles de recherche et d’export. **Aide → Log** ouvre le journal de la session. Chaque ligne affiche l’heure, le panneau et le résultat. Une recherche interrompue par la fermeture d’un panneau apparaît comme annulée. Les échecs apparaissent en rouge avec leur message.

1. Saisissez un nom anglais dans chaque panneau, par exemple `caffeine` et `aspirin`, puis appuyez sur **Entrée** ou cliquez sur **Rechercher**. Si la recherche exacte échoue, l’application peut retrouver la casse du même titre Wikipédia.
2. Si la recherche échoue faute de correspondance, une fenêtre propose jusqu’à cinq titres de fiches chimiques de Wikipédia. Sélectionnez un titre et appuyez sur **Entrée** ou double-cliquez dessus. La recherche reprend dans le même panneau, qui conserve la dernière structure jusqu’au chargement de la suivante.
3. Cliquez sur **Wikimedia · fichier et licence** pour consulter la fiche du média affiché.
4. Cliquez sur **Exporter SVG…** lorsque le panneau affiche un dessin vectoriel. L’application enregistre le fichier `.svg` et une notice `.svg.attribution.txt` contenant la provenance, l’auteur si disponible et la licence indiquée par Wikimedia. Conservez les deux fichiers ensemble si vous partagez l’export.

## Formats pris en charge

| Format | Comportement |
| --- | --- |
| **SVG** | Format prioritaire. L’application peut rechercher un autre original vectoriel si le SVG de l’article encapsule une image. C’est le cas d’`isopropylphenidate`. |
| **PNG** | En secours, l’application peut afficher un PNG original de l’infobox ou extraire le PNG unique d’un conteneur SVG simple. Le panneau affiche la mention **PNG**, conserve le lien vers la source Wikimedia et masque **Exporter SVG…**. |

L’application cherche d’abord dans l’infobox chimique de l’article, y compris dans ses groupes d’images gauche et droite. Un SVG désigné comme dessin principal peut être affiché même si son nom diffère du titre ou si sa fiche ne contient pas de description. Les illustrations secondaires et les PNG doivent être décrits comme des dessins de structure. Chaque fichier est contrôlé à partir de sa provenance, de son format et de ses conditions de réutilisation.

Le rendu SVG prend en charge les motifs, les flèches et les symboles qui utilisent des références locales au dessin. Les styles de tracé et de texte peuvent cibler des classes ou des types d’éléments simples. Les proportions de chaque illustration sont conservées.

## Compiler la solution

Depuis la racine du dépôt, lancez la compilation Release.

```powershell
dotnet build .\MolecularStructureViewer.slnx --configuration Release
```

L’exécutable se trouve dans `MolecularStructureViewer\bin\Release\net10.0-windows\MolecularStructureViewer.exe`.

Lancez les tests automatisés, qui utilisent des réponses Wikipédia simulées et ouvrent brièvement des fenêtres.

```powershell
dotnet test .\MolecularStructureViewer.slnx
```

## Organisation du code

| Rôle | Fichiers |
| --- | --- |
| Fenêtre principale et panneaux réutilisables | [MainForm.cs](MolecularStructureViewer/Forms/MainForm.cs), [MoleculeViewer.cs](MolecularStructureViewer/Controls/MoleculeViewer.cs) |
| Historique des molécules affichées | [SearchHistory.cs](MolecularStructureViewer/Services/SearchHistory.cs), [Thumbnail.cs](MolecularStructureViewer/Services/Thumbnail.cs), [HistoryList.cs](MolecularStructureViewer/Controls/HistoryList.cs) |
| Couleurs et polices | [Theme.cs](MolecularStructureViewer/Controls/Theme.cs) |
| Recherche de l’article et récupération du média Wikimedia | [WikipediaService.cs](MolecularStructureViewer/Services/WikipediaService.cs) |
| Validation et rendu des illustrations | [SvgValidation.cs](MolecularStructureViewer/Services/SvgValidation.cs), [SvgPreview.cs](MolecularStructureViewer/Services/SvgPreview.cs), [PngPreview.cs](MolecularStructureViewer/Services/PngPreview.cs) |
| Export du dessin vectoriel et de sa notice | [SvgExport.cs](MolecularStructureViewer/Services/SvgExport.cs) |
| Tests automatisés | [MolecularStructureViewer.Tests](MolecularStructureViewer.Tests) |

Tous les panneaux travaillent indépendamment et partagent le même service Wikipédia. Le rendu vectoriel utilise [SVG.NET 3.4.8](https://www.nuget.org/packages/Svg/3.4.8).

La génération locale de structures avec RDKit et l’alignement automatique sont prévus dans la V0.2. Les étapes terminées, les vérifications et les travaux prévus figurent dans le [plan de développement](DEVELOPMENT_PLAN.md).
