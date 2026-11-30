using System.ComponentModel.DataAnnotations;
using PersonalFinanceTracker.DataAccess.Entities;

namespace PersonalFinanceTracker.BusinessLogic.DTOs;

public sealed class CreateRecurringOperationRequest
{
    [Required]
    public Guid? AccountId { get; set; }

    [Required]
    public Guid? CategoryId { get; set; }

    [Required]
    public OperationType? Type { get; set; }

    [Range(0.01, double.MaxValue)]
    public decimal Amount { get; set; }

    [MaxLength(500)]
    public string? Comment { get; set; }

    [Required]
    public Frequency? Frequency { get; set; }

    [Required]
    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }
}