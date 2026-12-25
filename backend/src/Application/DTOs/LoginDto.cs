using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace FormBuilderWithAnalytics.src.Application.DTOs
{
    // Для входа нужны логин и пароль.
    public class LoginDto
    {
        [JsonPropertyName("login")]
        [Required]
        public string Login { get; set; }

        [Required]
        public string Password { get; set; }
    }
}
