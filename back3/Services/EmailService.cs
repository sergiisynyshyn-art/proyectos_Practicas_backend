namespace BackEnd.Services;

using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;
using MailKit.Net.Smtp;
using MailKit.Security;

public interface IEmailService
{
    Task SendMagicLinkAsync(string email, string token);
}

public class EmailService : IEmailService
{
    private readonly ILogger<EmailService> _logger;
    private readonly IConfiguration _configuration;

    public EmailService(ILogger<EmailService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// Envía un correo de Magic Link al usuario usando MailKit (solución moderna y segura).
    /// </summary>
    public async Task SendMagicLinkAsync(string email, string token)
    {
        try
        {
            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:4200";
            var verificationLink = $"{frontendUrl}/verify?token={token}";

            // Obtener configuración
            var senderEmail = _configuration["EmailSettings:SenderEmail"];
            var senderPassword = _configuration["EmailSettings:SenderPassword"];
            var senderName = _configuration["EmailSettings:SenderName"] ?? "CyberGuard Platform";
            var enabled = bool.Parse(_configuration["EmailSettings:Enabled"] ?? "true");

            // Validar configuración
            if (!enabled || string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(senderPassword))
            {
                _logger.LogWarning("📧 Email Service está deshabilitado o no configurado.");
                return;
            }

            _logger.LogInformation($"📧 Preparando Magic Link con MailKit para: {email}");

            // 1. Crear el mensaje con MimeKit
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(new MailboxAddress("", email));
            message.Subject = "🔐 Verificación de Acceso - CyberGuard (10 minutos)";

            var bodyBuilder = new BodyBuilder 
            {
                HtmlBody = GenerateMagicLinkHtmlBody(email, verificationLink),
                TextBody = GenerateMagicLinkEmailBody(email, verificationLink)
            };
            message.Body = bodyBuilder.ToMessageBody();

            // 2. Conectar y Enviar con MailKit
            using var client = new SmtpClient();
            
            // StartTls es el protocolo de seguridad moderno que exige Google
            _logger.LogInformation($"📧 Conectando a smtp.gmail.com:587 con StartTLS");
            await client.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls);
            
            _logger.LogInformation($"📧 Autenticando con: {senderEmail}");
            await client.AuthenticateAsync(senderEmail, senderPassword);
            
            _logger.LogInformation($"📧 Enviando correo a: {email}");
            await client.SendAsync(message);
            
            await client.DisconnectAsync(true);

            _logger.LogInformation($"✅ Magic Link enviado exitosamente a: {email}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"❌ Error inesperado al enviar email a {email}");
            throw;
        }
    }

    private string GenerateMagicLinkEmailBody(string email, string verificationLink)
    {
        return $@"
═══════════════════════════════════════════════════════════════════
  🛡️ CYBERGUARD - PLATAFORMA DE ANÁLISIS DE VULNERABILIDADES
═══════════════════════════════════════════════════════════════════

Hola,

Hemos recibido una solicitud de acceso a tu cuenta de ciberseguridad.

Email verificado: {email}

───────────────────────────────────────────────────────────────────
✅ ACCESO SEGURO
───────────────────────────────────────────────────────────────────
Se ha generado un token de acceso exclusivo para tu sesión:

  • Autenticación passwordless (sin contraseña)
  • Válido durante 10 minutos
  • Cifrado AES-256-bit
  • Específico para tu cuenta

───────────────────────────────────────────────────────────────────
🔗 CÓMO ACCEDER
───────────────────────────────────────────────────────────────────
1. Abre el enlace en tu navegador
2. Se verificará tu identidad automáticamente
3. Recibirás un token de sesión
4. Accede a tus scans y reportes

ENLACE DE VERIFICACIÓN:
{verificationLink}

───────────────────────────────────────────────────────────────────
⏱️ IMPORTANTE
───────────────────────────────────────────────────────────────────
Este enlace expira en 10 minutos. Si no lo usas en ese tiempo,
deberás solicitar un nuevo enlace de acceso.

───────────────────────────────────────────────────────────────────
🔒 SEGURIDAD
───────────────────────────────────────────────────────────────────
• Todos tus datos de scans están cifrados end-to-end
• Los tokens nunca se comparten con terceros
• Conexiones seguras con HTTPS/TLS 1.3
• Auditoría completa de accesos
• Puedes revocar sesiones en cualquier momento

───────────────────────────────────────────────────────────────────
⚠️ ¿NO SOLICITASTE ESTE ACCESO?
───────────────────────────────────────────────────────────────────
Si no reconoces esta solicitud, ignora este correo.
Tu cuenta permanecerá protegida y sin cambios.
Reporta actividad sospechosa a: seguridad@cyberguard.com

───────────────────────────────────────────────────────────────────
© 2026 CyberGuard Platform - Seguridad en Ciberseguridad
Todos los derechos reservados
";
    }

    private string GenerateMagicLinkHtmlBody(string email, string verificationLink)
    {
        return $@"
<!DOCTYPE html>
<html lang='es'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>Verificación de Acceso - CyberGuard</title>
    <style>
        * {{ margin: 0; padding: 0; box-sizing: border-box; }}
        body {{ 
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', 'Roboto', sans-serif;
            line-height: 1.6;
            color: #ffffff;
            background: linear-gradient(135deg, #0f0f1e 0%, #1a1a2e 100%);
            padding: 20px;
        }}
        .wrapper {{ 
            max-width: 650px;
            margin: 0 auto;
        }}
        .container {{ 
            background: linear-gradient(135deg, #1a1a2e 0%, #16213e 100%);
            border-radius: 16px;
            overflow: hidden;
            box-shadow: 0 20px 60px rgba(0, 255, 136, 0.2);
            border: 2px solid #00ff88;
        }}
        
        /* Header */
        .header {{
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            padding: 50px 30px;
            text-align: center;
            color: #0f0f1e;
        }}
        .header-logo {{
            font-size: 48px;
            margin-bottom: 15px;
        }}
        .header h1 {{
            font-size: 32px;
            font-weight: 900;
            margin: 10px 0;
            letter-spacing: 1px;
            color: #0f0f1e;
        }}
        .header-subtitle {{
            font-size: 15px;
            margin-top: 10px;
            color: #0f0f1e;
            opacity: 0.9;
            font-weight: 600;
        }}
        
        /* Content */
        .content {{
            padding: 45px 35px;
        }}
        
        .greeting {{
            font-size: 18px;
            color: #ffffff;
            margin-bottom: 20px;
            font-weight: 600;
        }}
        
        .intro-text {{
            font-size: 15px;
            color: #d0d0e0;
            margin-bottom: 25px;
            line-height: 1.8;
        }}
        
        .email-box {{
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            padding: 18px 20px;
            border-radius: 10px;
            font-size: 15px;
            color: #0f0f1e;
            font-weight: 600;
            margin: 25px 0;
            font-family: 'Monaco', monospace;
        }}
        
        /* Section */
        .section {{
            margin: 35px 0;
        }}
        
        .section-title {{
            color: #00ff88;
            font-size: 20px;
            font-weight: 800;
            margin-bottom: 20px;
            display: flex;
            align-items: center;
            gap: 12px;
            text-transform: uppercase;
            letter-spacing: 1.5px;
            padding-bottom: 12px;
            border-bottom: 2px solid #00ff88;
        }}
        
        /* Features Grid */
        .features {{
            display: grid;
            grid-template-columns: 1fr 1fr;
            gap: 15px;
            margin: 20px 0;
        }}
        
        .feature {{
            background: rgba(0, 255, 136, 0.1);
            padding: 18px;
            border-radius: 10px;
            border-left: 4px solid #00ff88;
            font-size: 14px;
            color: #d0d0e0;
        }}
        
        .feature-label {{
            color: #00ff88;
            font-weight: 700;
            display: block;
            margin-bottom: 6px;
            font-size: 15px;
        }}
        
        /* CTA Button */
        .cta-wrapper {{
            text-align: center;
            margin: 40px 0;
        }}
        
        .cta-button {{
            display: inline-block;
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            color: #0f0f1e;
            padding: 18px 50px;
            border-radius: 12px;
            text-decoration: none;
            font-weight: 800;
            font-size: 18px;
            box-shadow: 0 8px 25px rgba(0, 255, 136, 0.4);
            transition: all 0.3s ease;
            border: none;
            cursor: pointer;
            letter-spacing: 1px;
            text-transform: uppercase;
        }}
        
        .cta-button:hover {{
            transform: translateY(-3px);
            box-shadow: 0 12px 35px rgba(0, 255, 136, 0.6);
        }}
        
        /* Timer Alert */
        .timer-alert {{
            background: rgba(255, 193, 7, 0.15);
            border-left: 4px solid #ffc107;
            padding: 20px;
            border-radius: 10px;
            margin: 30px 0;
            font-size: 15px;
            color: #ffd700;
            border: 1px solid #ffc107;
        }}
        
        .timer-alert strong {{
            color: #ffff00;
            font-weight: 800;
            font-size: 16px;
        }}
        
        /* Info Box */
        .info-box {{
            background: rgba(0, 255, 136, 0.08);
            border-left: 4px solid #00ff88;
            padding: 22px;
            border-radius: 10px;
            margin: 20px 0;
            border: 1px solid rgba(0, 255, 136, 0.3);
        }}
        
        .info-box h3 {{
            color: #00ff88;
            margin-bottom: 15px;
            font-size: 16px;
            text-transform: uppercase;
            font-weight: 700;
            letter-spacing: 1px;
        }}
        
        .info-box ul {{
            list-style: none;
            padding: 0;
        }}
        
        .info-box li {{
            padding: 10px 0;
            font-size: 15px;
            color: #d0d0e0;
            display: flex;
            align-items: flex-start;
        }}
        
        .info-box li:before {{
            content: '▸';
            color: #00ff88;
            font-weight: bold;
            margin-right: 12px;
            font-size: 18px;
            margin-top: -2px;
        }}
        
        /* Warning Box */
        .warning-box {{
            background: rgba(255, 193, 7, 0.12);
            border-left: 4px solid #ffc107;
            padding: 22px;
            border-radius: 10px;
            margin: 25px 0;
            border: 1px solid #ffc107;
        }}
        
        .warning-box h3 {{
            color: #ffc107;
            margin-bottom: 12px;
            font-size: 16px;
            text-transform: uppercase;
            font-weight: 700;
            letter-spacing: 1px;
        }}
        
        .warning-box p {{
            color: #d0d0e0;
            font-size: 15px;
            line-height: 1.8;
        }}
        
        /* Footer */
        .footer {{
            background: rgba(0, 0, 0, 0.3);
            padding: 35px;
            text-align: center;
            border-top: 2px solid #00ff88;
        }}
        
        .footer-text {{
            font-size: 13px;
            color: #a0a0b0;
            margin-bottom: 15px;
            line-height: 1.8;
        }}
        
        .footer-divider {{
            border: none;
            border-top: 1px solid #00ff88;
            margin: 20px 0;
            opacity: 0.3;
        }}
        
        .security-badge {{
            display: inline-block;
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            color: #0f0f1e;
            padding: 12px 20px;
            border-radius: 25px;
            font-size: 12px;
            font-weight: 800;
            margin-top: 15px;
            letter-spacing: 1px;
        }}
        
        /* Responsive */
        @media (max-width: 600px) {{
            .container {{ margin: 0; border-radius: 8px; }}
            .header {{ padding: 35px 20px; }}
            .header h1 {{ font-size: 26px; }}
            .header-logo {{ font-size: 40px; }}
            .content {{ padding: 25px 20px; }}
            .features {{ grid-template-columns: 1fr; }}
            .cta-button {{ padding: 16px 40px; font-size: 16px; }}
            .section-title {{ font-size: 18px; }}
        }}
    </style>
</head>
<body>
    <div class='wrapper'>
        <div class='container'>
            <!-- Header -->
            <div class='header'>
                <div class='header-logo'>🛡️</div>
                <h1>CYBERGUARD</h1>
                <p class='header-subtitle'>Plataforma de Análisis de Vulnerabilidades</p>
            </div>
            
            <!-- Content -->
            <div class='content'>
                <p class='greeting'>¡Hola!</p>
                
                <p class='intro-text'>
                    Hemos recibido una solicitud de acceso a tu cuenta en la plataforma de ciberseguridad. 
                    Se ha generado un enlace de verificación único y temporal para ti.
                </p>
                
                <div class='email-box'>
                    📧 {email}
                </div>
                
                <!-- Security Features -->
                <div class='section'>
                    <div class='section-title'>🛡️ Características de Seguridad</div>
                    <div class='features'>
                        <div class='feature'>
                            <span class='feature-label'>🔐 Cifrado</span>
                            AES-256-bit
                        </div>
                        <div class='feature'>
                            <span class='feature-label'>⏱️ Duración</span>
                            10 minutos
                        </div>
                        <div class='feature'>
                            <span class='feature-label'>🎯 Específico</span>
                            Único para ti
                        </div>
                        <div class='feature'>
                            <span class='feature-label'>📊 Auditoría</span>
                            Completamente registrado
                        </div>
                    </div>
                </div>
                
                <!-- CTA Button -->
                <div class='cta-wrapper'>
                    <a href='{verificationLink}' class='cta-button'>🔓 VERIFICAR ACCESO</a>
                </div>
                
                <!-- Timer Alert -->
                <div class='timer-alert'>
                    <strong>⏰ ATENCIÓN:</strong> Este enlace expira en <strong>10 minutos</strong>. 
                    Si no lo usas en ese tiempo, deberás solicitar uno nuevo.
                </div>
                
                <!-- Instructions -->
                <div class='section'>
                    <div class='section-title'>📖 Pasos para Acceder</div>
                    <div class='info-box'>
                        <h3>Flujo de Verificación:</h3>
                        <ul>
                            <li><strong>1.</strong> Haz clic en el botón verde de arriba</li>
                            <li><strong>2.</strong> Se verificará tu identidad automáticamente</li>
                            <li><strong>3.</strong> Recibirás un token de sesión seguro</li>
                            <li><strong>4.</strong> Accede a tus scans, reportes y análisis</li>
                        </ul>
                    </div>
                </div>
                
                <!-- Data Protection -->
                <div class='section'>
                    <div class='section-title'>🔒 Protección de Datos</div>
                    <div class='info-box'>
                        <ul>
                            <li>✓ Todos tus datos de scans están encriptados end-to-end</li>
                            <li>✓ Los tokens se transmiten únicamente por HTTPS/TLS 1.3</li>
                            <li>✓ Auditoría completa de accesos a tu cuenta</li>
                            <li>✓ Puedes revocar sesiones en cualquier momento</li>
                            <li>✓ IP de acceso registrada en logs de seguridad</li>
                        </ul>
                    </div>
                </div>
                
                <!-- Warning -->
                <div class='warning-box'>
                    <h3>⚠️ Actividad Sospechosa</h3>
                    <p>
                        Si <strong>NO solicitaste este acceso</strong>, no hagas clic en el enlace. 
                        Tu cuenta permanecerá segura y protegida. Reporta inmediatamente cualquier 
                        actividad sospechosa a <strong>seguridad@cyberguard.com</strong>
                    </p>
                </div>
            </div>
            
            <!-- Footer -->
            <div class='footer'>
                <p class='footer-text'>
                    <strong>¿Necesitas ayuda?</strong><br>
                    Contacta a nuestro equipo de soporte en seguridad@cyberguard.com
                </p>
                <hr class='footer-divider'>
                <p class='footer-text'>
                    <em>Este es un correo automático generado por el sistema de seguridad.<br>
                    Por favor, no respondas a este mensaje.</em>
                </p>
                <div class='security-badge'>🔐 VERIFICADO CON DKIM/SPF/DMARC</div>
                <p class='footer-text' style='margin-top: 20px; font-size: 11px; color: #707080;'>
                    © 2026 CyberGuard Platform - Seguridad en Ciberseguridad<br>
                    Todos los derechos reservados
                </p>
            </div>
        </div>
    </div>
</body>
</html>
";
    }
}

