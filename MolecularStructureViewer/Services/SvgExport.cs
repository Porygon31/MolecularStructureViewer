using System.Text;
using MolecularStructureViewer.Models;

namespace MolecularStructureViewer.Services
{
    /// <summary>Enregistre un dessin SVG et, à côté, une notice qui cite son auteur, sa licence et sa provenance.</summary>
    internal static class SvgExport
    {
        // Première ligne de chaque notice. Elle évite de remplacer un fichier étranger qui porterait le même nom.
        private const string NoticeHeading = "Attribution Wikimedia";

        /// <summary>
        /// Écrit les deux fichiers ou aucun : si l’enregistrement du dessin échoue, l’ancienne notice est remise en place.
        /// </summary>
        internal static void Save(string path, string content, WikimediaSource source)
        {
            string svgPath = Path.GetFullPath(path);
            string noticePath = svgPath + ".attribution.txt";
            // Les fichiers sont d’abord écrits sous un nom provisoire, dans le même dossier : les mettre en place revient
            // alors à les renommer.
            string temporary = Path.Combine(Path.GetDirectoryName(svgPath)!, $".msv-{Guid.NewGuid():N}");
            string pendingSvg = temporary + ".svg";
            string pendingNotice = temporary + ".txt";
            string previousNotice = temporary + ".bak";
            bool noticeWritten = false;
            bool preserveBackup = false;
            try
            {
                // Prépare les deux fichiers avant de remplacer les destinations.
                File.WriteAllText(pendingSvg, content, new UTF8Encoding(false));
                File.WriteAllLines(pendingNotice,
                [
                    NoticeHeading,
                    $"Fichier : {source.FileName}",
                    $"Auteur : {source.Author ?? "Voir la fiche du fichier"}",
                    $"Crédit : {source.Credit ?? "Voir la fiche du fichier"}",
                    $"Attribution : {source.Attribution ?? "Voir la fiche du fichier"}",
                    $"Licence : {source.License}",
                    $"Lien de licence : {source.LicenseUrl ?? source.FilePageUrl.AbsoluteUri}",
                    $"Article Wikipédia : {source.ArticleUrl}",
                    $"Fiche et licence Wikimedia : {source.FilePageUrl}",
                    $"SVG original : {source.FileUrl}"
                ], new UTF8Encoding(false));

                // Une notice existe déjà. Vérifier qu’elle vient de ce programme, puis en garder une copie jusqu’à la fin.
                if (File.Exists(noticePath))
                {
                    using (var existing = File.OpenText(noticePath))
                    {
                        if (existing.ReadLine() != NoticeHeading)
                        {
                            throw new IOException("Un autre fichier occupe le nom de la notice d’attribution.");
                        }
                    }
                    File.Replace(pendingNotice, noticePath, previousNotice);
                }
                else
                {
                    File.Move(pendingNotice, noticePath);
                }

                noticeWritten = true;
                File.Move(pendingSvg, svgPath, overwrite: true);
            }
            catch
            {
                // Le dessin n’a pas pu être enregistré : annuler aussi la nouvelle notice.
                if (noticeWritten)
                {
                    // Si même cette annulation échoue, la copie de l’ancienne notice est conservée.
                    preserveBackup = true;
                    if (File.Exists(previousNotice))
                    {
                        File.Move(previousNotice, noticePath, overwrite: true);
                    }
                    else
                    {
                        File.Delete(noticePath);
                    }
                    preserveBackup = false;
                }
                throw;
            }
            finally
            {
                // Efface les fichiers provisoires qui restent.
                File.Delete(pendingSvg);
                File.Delete(pendingNotice);
                if (!preserveBackup)
                {
                    File.Delete(previousNotice);
                }
            }
        }
    }
}
