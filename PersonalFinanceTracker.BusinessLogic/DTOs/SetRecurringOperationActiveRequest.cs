using System.ComponentModel.DataAnnotations;

namespace PersonalFinanceTracker.BusinessLogic.DTOs;

public sealed class SetRecurringOperationActiveRequest
{
    [Required]
    public bool? IsActive { get; set; }
}