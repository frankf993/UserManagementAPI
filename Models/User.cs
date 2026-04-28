using System.ComponentModel.DataAnnotations;

public record User(
    [property: Required] string Name,
    [property: Range(0, 130)] int Age,
    [property: Required, EmailAddress] string Email
);
