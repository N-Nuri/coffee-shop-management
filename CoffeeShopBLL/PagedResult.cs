namespace CoffeeShopBLL {
    // Một trang kết quả (Next/Previous) dùng cho danh sách đơn hàng trong ca.
    public class PagedResult<T> {
        public List<T> Items { get; }
        public int Page { get; }          // trang hiện tại (đã được kẹp vào [1, TotalPages])
        public int PageSize { get; }
        public int TotalCount { get; }    // tổng số kết quả (trước khi cắt trang)
        public int TotalPages { get; }
        public bool HasPrevious => Page > 1;
        public bool HasNext => Page < TotalPages;

        public PagedResult(List<T> allMatches, int page, int pageSize) {
            PageSize = pageSize < 1 ? 10 : pageSize;
            TotalCount = allMatches.Count;
            TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
            Page = Math.Min(Math.Max(page, 1), TotalPages);
            Items = allMatches.Skip((Page - 1) * PageSize).Take(PageSize).ToList();
        }
    }

    // So khớp chuỗi tìm kiếm không phân biệt hoa/thường và dấu tiếng Việt ("ca phe" khớp "Cà phê").
    public static class TextSearch {
        public static string Normalize(string? text) {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string decomposed = text.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(decomposed.Length);
            foreach (char c in decomposed) {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark)
                    continue;
                sb.Append(c == 'đ' ? 'd' : c);
            }
            return sb.ToString();
        }

        public static bool Matches(string? haystack, string normalizedQuery) =>
            normalizedQuery.Length == 0 || Normalize(haystack).Contains(normalizedQuery);
    }
}
