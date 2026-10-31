using CVFlow.Application.Exceptions;

namespace CVFlow.Application.Jobs;

// UTF-16 character bounds, not provider token or monetary quotas. Never truncate criteria.
public static class RecruitmentInputLimits
{
    public const int MaxDescriptionLength = 20_000;
    public const int MaxRequirements = 20;
    public const int MaxRequirementLength = 2_000;
    public const int MaxRequirementTotalLength = 20_000;
    public const int MaxRuleValueLength = 1_000;
    public const int MaxScreeningCandidates = 100;
    public const int MaxScreeningPayloadLength = 16 * 1024;
    public const int MaxJsonBodyBytes = 256 * 1024;

    public static void Description(string? value, bool required = false)
    {
        if ((required && string.IsNullOrWhiteSpace(value)) || value?.Length > MaxDescriptionLength)
            throw new RecruitmentInputException("JD cần có nội dung khi phân tích và tối đa 20.000 ký tự.");
    }

    public static void Job(string title, string? department, string? description)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 255 || department?.Length > 100)
            throw new RecruitmentInputException("Tiêu đề cần 1–255 ký tự; bộ phận tối đa 100 ký tự.");
        Description(description);
    }

    public static void Requirements(IEnumerable<(string? Category, string? Text, string? RuleValue)> values)
    {
        var count = 0;
        var total = 0;
        foreach (var item in values)
        {
            if (++count > MaxRequirements)
                throw new RecruitmentInputException("Mỗi phiên bản hỗ trợ tối đa 20 tiêu chí; không tự cắt bỏ tiêu chí.");
            if (string.IsNullOrWhiteSpace(item.Category) || item.Category.Length > 100 ||
                string.IsNullOrWhiteSpace(item.Text) || item.Text.Length > MaxRequirementLength ||
                item.RuleValue?.Length > MaxRuleValueLength)
                throw new RecruitmentInputException("Nhóm cần 1–100 ký tự; tiêu chí cần 1–2.000 ký tự; giá trị quy tắc tối đa 1.000 ký tự.");
            total += item.Category.Length + item.Text.Length + (item.RuleValue?.Length ?? 0);
            if (total > MaxRequirementTotalLength)
                throw new RecruitmentInputException("Tổng nội dung tiêu chí và quy tắc tối đa 20.000 ký tự.");
        }
        if (count == 0) throw new RecruitmentInputException("Cần ít nhất một tiêu chí.");
    }
}
