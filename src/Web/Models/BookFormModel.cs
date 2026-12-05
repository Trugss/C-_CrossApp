using System.ComponentModel.DataAnnotations;
using Contracts;

namespace Web.Models;

public sealed class BookFormModel
{
    [Required(ErrorMessage = "ISBN обов'язковий.")]
    [StringLength(20, ErrorMessage = "ISBN до 20 символів.")]
    public string Isbn { get; set; } = "";

    [Required(ErrorMessage = "Назва обов'язкова.")]
    [StringLength(200, ErrorMessage = "Назва до 200 символів.")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Автор обов'язковий.")]
    [StringLength(100, ErrorMessage = "Автор до 100 символів.")]
    public string Author { get; set; } = "";

    [Range(1450, 2100, ErrorMessage = "Рік від 1450 до 2100.")]
    public int Year { get; set; } = DateTime.Today.Year;

    [Range(1, 1000, ErrorMessage = "Примірників від 1 до 1000.")]
    public int Copies { get; set; } = 1;

    public SaveBookRequest ToRequest() => new(Isbn.Trim(), Title.Trim(), Author.Trim(), Year, Copies);

    public static BookFormModel From(BookDto book) => new()
    {
        Isbn = book.Isbn,
        Title = book.Title,
        Author = book.Author,
        Year = book.Year,
        Copies = book.Copies
    };
}
