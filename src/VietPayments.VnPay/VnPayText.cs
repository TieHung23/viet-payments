using System.Globalization;
using System.Text;

namespace VietPayments.VnPay;

internal static class VnPayText
{
    private const int MaxLength = 255;

    // vnp_OrderInfo must be Vietnamese without diacritics or special characters.
    public static string ToOrderInfo(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(c switch
            {
                'đ' => 'd',
                'Đ' => 'D',
                _ when char.IsAsciiLetterOrDigit(c) || c is '.' or ',' or ':' or '-' or '_' => c,
                _ => ' ',
            });
        }

        var clean = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return clean.Length <= MaxLength ? clean : clean[..MaxLength].TrimEnd();
    }
}
