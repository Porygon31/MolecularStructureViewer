namespace MolecularStructureViewer.Controls
{
    /// <summary>
    /// Couleurs et polices de la « Table lumineuse ». En contraste élevé, les couleurs de Windows les remplacent.
    /// </summary>
    internal static class Theme
    {
        // Les couleurs sont relues à chaque usage : un changement de contraste dans Windows s’applique donc sans redémarrer.

        // Fonds : fenêtre, colonne de gauche et listes, puis bande sous le dessin et ligne choisie ou survolée.
        internal static Color Window => Pick(0x1E2124, SystemColors.Window);
        internal static Color Rail => Pick(0x17191C, SystemColors.Window);
        internal static Color Strip => Pick(0x2A2E32, SystemColors.Window);
        // Traits : séparations et cadres discrets, puis contour des champs et des boutons.
        internal static Color Line => Pick(0x3A3F45, SystemColors.WindowText);
        internal static Color Outline => Pick(0x7D858D, SystemColors.WindowText);
        // Textes : principal, secondaire et message d’erreur.
        internal static Color Text => Pick(0xECEEF0, SystemColors.WindowText);
        internal static Color SoftText => Pick(0xA9B0B7, SystemColors.WindowText);
        internal static Color Error => Pick(0xFF9A8B, SystemColors.WindowText);

        // Jaune : panneau visé, champ actif et bouton principal.
        internal static Color Accent => Pick(0xF2C14E, SystemColors.Highlight);
        internal static Color OnAccent => Pick(0x1E2124, SystemColors.HighlightText);
        internal static Color AccentText => Pick(0xF2C14E, SystemColors.WindowText);

        // La police par défaut de WinForms, de 9 points, suit la taille du texte choisie dans Windows.
        private static readonly float TextScale = Control.DefaultFont.SizeInPoints / 9F;

        // Titres : police de Windows 11, puis celle de Windows 10.
        internal static Font TitleFont { get; } =
            Create("Segoe UI Variable Display Light", 21F * TextScale) ?? new Font("Segoe UI Light", 21F * TextScale);
        internal static Font BodyFont { get; } = new("Segoe UI", 9.75F * TextScale);
        internal static Font SmallFont { get; } = new("Segoe UI", 9F * TextScale);

        /// <summary>
        /// Donne à un bouton l’apparence commune. isPrimary le met en jaune, pour l’action principale. isQuiet retire son
        /// contour et atténue son texte.
        /// </summary>
        internal static void Style(Button button, bool isPrimary = false, bool isQuiet = false)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = isPrimary ? Accent : Window;
            button.ForeColor = isPrimary ? OnAccent : isQuiet ? SoftText : Text;
            button.FlatAppearance.BorderColor = isPrimary ? Accent : Outline;
            button.FlatAppearance.BorderSize = isQuiet ? 0 : 1;
            button.FlatAppearance.MouseOverBackColor = isPrimary ? Accent : Line;
        }

        // Police d’icônes de Windows 11, puis celle de Windows 10.
        internal static Font IconFont { get; } =
            Create("Segoe Fluent Icons", 9F * TextScale) ?? new Font("Segoe MDL2 Assets", 9F * TextScale);

        // Choisit la couleur du thème ou, si le contraste élevé est activé, celle de Windows. 0xFF000000 la rend opaque.
        private static Color Pick(int color, Color highContrast) =>
            SystemInformation.HighContrast ? highContrast : Color.FromArgb(unchecked((int)0xFF000000) | color);

        // Windows remplace sans prévenir une police absente. Seul son nom révèle ce remplacement.
        private static Font? Create(string name, float size)
        {
            var font = new Font(name, size);
            if (font.Name == name)
            {
                return font;
            }

            font.Dispose();
            return null;
        }
    }
}
