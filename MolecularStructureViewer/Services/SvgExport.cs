using System.Text;
using MolecularStructureViewer.Models;

namespace MolecularStructureViewer.Services
{
    internal static class SvgExport
    {
        private const string NoticeHeading = "Attribution Wikimedia";

        internal static void Save(string path, string content, WikimediaSource source)
        {
            string svgPath = Path.GetFullPath(path);
            string noticePath = svgPath + ".attribution.txt";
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
                if (noticeWritten)
                {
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
