namespace BackEnd.DTOs;

public class MagicLinkRequestDto
{
    public string Email { get; set; } = null!;
}

public class MagicLinkVerifyDto
{
    public string Token { get; set; } = null!;
}

public class MagicLinkResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
}

public class AuthTokenResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
    public SessionTokenDto? Data { get; set; }
}

public class SessionTokenDto
{
    public string SessionToken { get; set; } = null!;
    public string UserId { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Name { get; set; } = null!;
    public int ExpiresIn { get; set; } // en minutos
    public DateTime ExpiresAt { get; set; }
}

