using System.Collections.Generic;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Track;
using UnityEngine;
using UnityEngine.UI;

namespace TrackTycoon.Player
{
    /// <summary>Tells the player what the hands can do right now. Texts move to localization in Step 8.</summary>
    public sealed class BuildHud : MonoBehaviour
    {
        [SerializeField] Builder builder;
        [SerializeField] Text hint;

        void LateUpdate()
        {
            string text = Describe();
            if (hint.text != text)
            {
                hint.text = text;
            }
        }

        string Describe()
        {
            if (builder.LookedAtSwitch != null)
            {
                return DescribeSwitch();
            }

            if (builder.Carried != null)
            {
                string fit = builder.TargetRefusal == BuildRefusal.None
                    ? "Sol tık: tak"
                    : Explain(builder.TargetRefusal);
                return $"{NameOf(builder.Carried.Type)}\n{fit}   |   R / tekerlek: döndür   |   Sağ tık: yere bırak";
            }

            if (builder.LookedAtPiece == null)
            {
                return string.Empty;
            }

            BuildRefusal refusal = builder.Site.CanTake(builder.PlayerNumber, builder.LookedAtPiece);
            string take = builder.Site.IsFitted(builder.LookedAtPiece) ? "Sol tık: sök" : "Sol tık: al";
            return $"{NameOf(builder.LookedAtPiece.Type)}\n{(refusal == BuildRefusal.None ? take : Explain(refusal))}";
        }

        string DescribeSwitch()
        {
            if (builder.Site.KartsAreDriving)
            {
                return "Şalter\nSol tık: kartları kaldır, pisti aç";
            }

            TrackReport report = builder.Site.Validate();
            return report.IsValid
                ? "Şalter\nSol tık: kartları başlat"
                : "Şalter\nPist hazır değil: " + string.Join(", ", Missing(report));
        }

        static IEnumerable<string> Missing(TrackReport report)
        {
            return report.Issues.GroupBy(issue => issue.Kind).Select(group =>
            {
                switch (group.Key)
                {
                    case TrackIssueKind.NoPieces: return "hiç parça yok";
                    case TrackIssueKind.OpenEnd: return $"{group.Count()} açık uç";
                    case TrackIssueKind.SeparatePiece: return $"{group.Count()} parça piste bağlı değil";
                    case TrackIssueKind.MissingStartLine: return "başlangıç çizgisi yok";
                    case TrackIssueKind.ExtraStartLine: return "birden fazla başlangıç çizgisi var";
                    default: return "üst üste parça var";
                }
            });
        }

        static string Explain(BuildRefusal refusal)
        {
            switch (refusal)
            {
                case BuildRefusal.TrackLocked: return "Kartlar sürerken pist değişmez";
                case BuildRefusal.OutsideLot: return "Arsanın dışı";
                case BuildRefusal.Overlap: return "Burada başka parça var";
                case BuildRefusal.LoosePieceInTheWay: return "Önce yerdeki paketi kaldır";
                case BuildRefusal.PieceInUse: return "Bunu başkası taşıyor";
                default: return "Olmaz";
            }
        }

        static string NameOf(TrackPieceType type)
        {
            switch (type)
            {
                case TrackPieceType.Straight: return "Düzlük";
                case TrackPieceType.LongStraight: return "Uzun düzlük";
                case TrackPieceType.CornerLeft: return "Sol viraj";
                case TrackPieceType.CornerRight: return "Sağ viraj";
                case TrackPieceType.WideCorner: return "Geniş viraj";
                default: return "Başlangıç çizgisi";
            }
        }
    }
}
