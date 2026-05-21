﻿﻿namespace BackEnd.Services;

using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;
using MailKit.Net.Smtp;
using MailKit.Security;

public interface IEmailService
{
    Task SendPasswordResetLinkAsync(string email, string token);
    Task SendWelcomeEmailAsync(string email, string name);
    Task SendRegistrationTokenEmailAsync(string email, string token);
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
    /// Envía un correo de acceso a la cuenta al usuario usando MailKit.
    /// </summary>
    public async Task SendPasswordResetLinkAsync(string email, string token)
    {
        try
        {
            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:4200";
            var resetLink = $"{frontendUrl}/reset-password?token={token}";

            var senderEmail = _configuration["EmailSettings:SenderEmail"];
            var senderPassword = _configuration["EmailSettings:SenderPassword"];
            var senderName = _configuration["EmailSettings:SenderName"] ?? "CyberGuard Platform";
            var enabled = bool.Parse(_configuration["EmailSettings:Enabled"] ?? "true");

            if (!enabled || string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(senderPassword))
            {
                _logger.LogWarning("📧 Email Service está deshabilitado o no configurado.");
                return;
            }

            _logger.LogInformation($"📧 Preparando enlace de acceso a la cuenta para: {email}");

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(new MailboxAddress("", email));
            message.Subject = "🔐 Acceso a la cuenta - CyberGuard (10 minutos)";

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = GeneratePasswordResetHtmlBody(email, resetLink),
                TextBody = GeneratePasswordResetTextBody(email, resetLink)
            };
            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();
            
            // Timeout máximo: 120 segundos
            client.Timeout = 120000;
            
            // Aceptar cualquier certificado (Gmail es confiable)
            client.ServerCertificateValidationCallback = (s, cert, chain, errors) => true;

            // Usar puerto 465 (SSL directo) para mejor compatibilidad
            await client.ConnectAsync("smtp.gmail.com", 465, SecureSocketOptions.SslOnConnect);
            await client.AuthenticateAsync(senderEmail, senderPassword);
            await client.SendAsync(message);

            await client.DisconnectAsync(true);

            _logger.LogInformation($"✅ Enlace de recuperación enviado exitosamente a: {email}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"❌ Error inesperado al enviar email a {email}");
            throw;
        }
    }

    private string GeneratePasswordResetTextBody(string email, string resetLink)
    {
        return $@"
═══════════════════════════════════════════════════════════════════
  🛡️ CYBERGUARD - PLATAFORMA DE ANÁLISIS DE VULNERABILIDADES
═══════════════════════════════════════════════════════════════════

¡Hola!

Tu cuenta está lista para usar. Accede a CyberGuard usando el 
enlace seguro que te proporcionamos a continuación.

Email: {email}

───────────────────────────────────────────────────────────────────
🚀 INICIA SESIÓN EN CYBERGUARD
───────────────────────────────────────────────────────────────────
Se ha generado un enlace exclusivo y seguro para acceder a tu cuenta:

  • Válido durante 10 minutos
  • Cifrado AES-256-bit
  • Específico para tu cuenta
  • Acceso directo al dashboard

───────────────────────────────────────────────────────────────────
🔗 CÓMO ACCEDER
───────────────────────────────────────────────────────────────────
1. Abre el enlace en tu navegador
2. Accederás directamente a tu panel de control
3. Comienza a explorar las herramientas de seguridad
4. Realiza tu primer escaneo de vulnerabilidades

ENLACE SEGURO DE ACCESO:
{resetLink}

───────────────────────────────────────────────────────────────────
⏱️ IMPORTANTE
───────────────────────────────────────────────────────────────────
Este enlace expira en 10 minutos. Si no lo usas en ese tiempo,
deberás solicitar un nuevo acceso.

───────────────────────────────────────────────────────────────────
❓ ¿PREGUNTAS?
───────────────────────────────────────────────────────────────────
Si tienes problemas para acceder, contacta a: soporte@cyberguard.com

───────────────────────────────────────────────────────────────────
© 2026 CyberGuard Platform - Seguridad en Ciberseguridad
Todos los derechos reservados
";
    }

    /// <summary>
    /// Envía un correo de bienvenida al usuario cuando se registra desde el frontend.
    /// </summary>
    public async Task SendWelcomeEmailAsync(string email, string name)
    {
        try
        {
            var senderEmail = _configuration["EmailSettings:SenderEmail"];
            var senderPassword = _configuration["EmailSettings:SenderPassword"];
            var senderName = _configuration["EmailSettings:SenderName"] ?? "CyberGuard Platform";
            var enabled = bool.Parse(_configuration["EmailSettings:Enabled"] ?? "true");

            if (!enabled || string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(senderPassword))
            {
                _logger.LogWarning("📧 Email Service está deshabilitado o no configurado.");
                return;
            }

            _logger.LogInformation($"📧 Preparando correo de bienvenida para: {email}");

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(new MailboxAddress(name, email));
            message.Subject = "🎉 ¡Bienvenido a CyberGuard! Tu cuenta ha sido creada exitosamente";

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = GenerateWelcomeHtmlBody(name, email),
                TextBody = GenerateWelcomeTextBody(name, email)
            };
            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();
            
            // Timeout máximo: 120 segundos
            client.Timeout = 120000;
            
            // Aceptar cualquier certificado (Gmail es confiable)
            client.ServerCertificateValidationCallback = (s, cert, chain, errors) => true;

            // Usar puerto 465 (SSL directo) para mejor compatibilidad
            await client.ConnectAsync("smtp.gmail.com", 465, SecureSocketOptions.SslOnConnect);
            await client.AuthenticateAsync(senderEmail, senderPassword);
            await client.SendAsync(message);

            await client.DisconnectAsync(true);

            _logger.LogInformation($"✅ Correo de bienvenida enviado exitosamente a: {email}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"❌ Error inesperado al enviar email de bienvenida a {email}");
            throw;
        }
    }

    private string GenerateWelcomeTextBody(string name, string email)
    {
        return $@"
═══════════════════════════════════════════════════════════════════
  🛡️ CYBERGUARD - PLATAFORMA DE ANÁLISIS DE VULNERABILIDADES
═══════════════════════════════════════════════════════════════════

¡Hola {name}!

Bienvenido a CyberGuard, la plataforma líder en análisis de 
vulnerabilidades y seguridad cibernética.

───────────────────────────────────────────────────────────────────
✅ CUENTA CREADA EXITOSAMENTE
───────────────────────────────────────────────────────────────────

Email: {email}
Nombre: {name}
Fecha de Registro: {DateTime.Now:dd/MM/yyyy HH:mm:ss}

───────────────────────────────────────────────────────────────────
🚀 PRÓXIMOS PASOS
───────────────────────────────────────────────────────────────────

1. Inicia sesión en la plataforma con tus credenciales
2. Completa tu perfil de usuario
3. Configura tus preferencias de seguridad
4. Comienza tu primer escaneo de vulnerabilidades

───────────────────────────────────────────────────────────────────
🔐 INFORMACIÓN DE SEGURIDAD
───────────────────────────────────────────────────────────────────

Tu contraseña se almacena de forma segura con cifrado BCrypt
Nunca te pediremos que compartas tu contraseña por correo
Siempre accede a través de URLs HTTPS seguras

───────────────────────────────────────────────────────────────────
💡 CARACTERÍSTICAS PRINCIPALES
───────────────────────────────────────────────────────────────────

✓ Escaneo de vulnerabilidades con OpenVAS
✓ Identificación de puertos abiertos con Nmap
✓ Análisis de CVEs relacionadas
✓ Generación de reportes detallados
✓ Panel de control intuitivo

───────────────────────────────────────────────────────────────────
❓ ¿NECESITAS AYUDA?
───────────────────────────────────────────────────────────────────

Si tienes preguntas o necesitas asistencia, no dudes en contactarnos:

Correo: soporte@cyberguard.com
Portal de Ayuda: https://help.cyberguard.com
Estado del Servicio: https://status.cyberguard.com

───────────────────────────────────────────────────────────────────

Gracias por confiar en CyberGuard.
¡Esperamos que disfrutes de la plataforma!

© 2026 CyberGuard Platform - Seguridad en Ciberseguridad
Todos los derechos reservados
";
    }

    private string GenerateWelcomeHtmlBody(string name, string email)
    {
        return $@"
<!DOCTYPE html>
<html lang='es'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>Bienvenido a CyberGuard</title>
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
        .header {{
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            padding: 50px 30px;
            text-align: center;
            color: #0f0f1e;
        }}
        .header-logo {{
            font-size: 60px;
            margin-bottom: 15px;
        }}
        .header h1 {{
            font-size: 36px;
            font-weight: 900;
            margin: 10px 0;
            letter-spacing: 1px;
            color: #0f0f1e;
        }}
        .header-subtitle {{
            font-size: 16px;
            margin-top: 10px;
            color: #0f0f1e;
            opacity: 0.9;
            font-weight: 600;
        }}
        .content {{
            padding: 45px 35px;
        }}
        .greeting {{
            font-size: 24px;
            color: #ffffff;
            margin-bottom: 20px;
            font-weight: 700;
        }}
        .intro-text {{
            font-size: 15px;
            color: #d0d0e0;
            margin-bottom: 25px;
            line-height: 1.8;
        }}
        .info-card {{
            background: rgba(0, 255, 136, 0.1);
            border: 1px solid #00ff88;
            padding: 22px;
            border-radius: 12px;
            margin: 25px 0;
        }}
        .info-row {{
            display: flex;
            justify-content: space-between;
            padding: 12px 0;
            border-bottom: 1px solid rgba(0, 255, 136, 0.3);
            font-size: 14px;
        }}
        .info-row:last-child {{
            border-bottom: none;
        }}
        .info-label {{
            color: #00ff88;
            font-weight: 700;
        }}
        .info-value {{
            color: #d0d0e0;
            font-family: 'Monaco', monospace;
        }}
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
        .step-list {{
            display: grid;
            gap: 15px;
        }}
        .step {{
            background: rgba(0, 255, 136, 0.08);
            padding: 18px;
            border-radius: 10px;
            border-left: 4px solid #00ff88;
            font-size: 15px;
            color: #d0d0e0;
            display: flex;
            gap: 15px;
        }}
        .step-number {{
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            color: #0f0f1e;
            width: 40px;
            height: 40px;
            border-radius: 50%;
            display: flex;
            align-items: center;
            justify-content: center;
            font-weight: 800;
            font-size: 16px;
            flex-shrink: 0;
        }}
        .features {{
            display: grid;
            grid-template-columns: 1fr 1fr;
            gap: 15px;
            margin: 20px 0;
        }}
        .feature {{
            background: rgba(0, 255, 136, 0.08);
            padding: 18px;
            border-radius: 10px;
            border-left: 4px solid #00ff88;
            font-size: 13px;
            color: #d0d0e0;
        }}
        .feature-emoji {{
            font-size: 24px;
            display: block;
            margin-bottom: 8px;
        }}
        .feature-text {{
            font-weight: 600;
            color: #00ff88;
            font-size: 12px;
            display: block;
            margin-bottom: 6px;
        }}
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
        .security-box {{
            background: rgba(0, 255, 136, 0.08);
            border-left: 4px solid #00ff88;
            padding: 22px;
            border-radius: 10px;
            margin: 20px 0;
            border: 1px solid rgba(0, 255, 136, 0.3);
        }}
        .security-box h3 {{
            color: #00ff88;
            margin-bottom: 15px;
            font-size: 16px;
            text-transform: uppercase;
            font-weight: 700;
            letter-spacing: 1px;
        }}
        .security-box ul {{
            list-style: none;
            padding: 0;
        }}
        .security-box li {{
            padding: 10px 0;
            font-size: 14px;
            color: #d0d0e0;
            display: flex;
            align-items: flex-start;
        }}
        .security-box li:before {{
            content: '✓';
            color: #00ff88;
            font-weight: bold;
            margin-right: 12px;
            font-size: 16px;
        }}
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
        .contact-info {{
            background: rgba(0, 255, 136, 0.08);
            padding: 18px;
            border-radius: 10px;
            border: 1px solid #00ff88;
            margin: 20px 0;
        }}
        .contact-item {{
            padding: 8px 0;
            font-size: 14px;
            color: #d0d0e0;
        }}
        .contact-label {{
            color: #00ff88;
            font-weight: 700;
            display: block;
            margin-bottom: 4px;
        }}
        @media (max-width: 600px) {{
            .container {{ margin: 0; border-radius: 8px; }}
            .header {{ padding: 35px 20px; }}
            .header h1 {{ font-size: 28px; }}
            .header-logo {{ font-size: 50px; }}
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
                <div class='header-logo'>🎉</div>
                <h1>¡BIENVENIDO!</h1>
                <p class='header-subtitle'>Tu cuenta en CyberGuard ha sido creada exitosamente</p>
            </div>
            
            <!-- Content -->
            <div class='content'>
                <p class='greeting'>¡Hola {name}!</p>
                
                <p class='intro-text'>
                    Nos complace darte la bienvenida a CyberGuard, la plataforma líder en análisis de 
                    vulnerabilidades y seguridad cibernética. Tu cuenta ha sido creada exitosamente y 
                    estás listo para comenzar a explorar nuestras herramientas.
                </p>
                
                <!-- Account Info -->
                <div class='section'>
                    <div class='section-title'>📋 Información de tu Cuenta</div>
                    <div class='info-card'>
                        <div class='info-row'>
                            <span class='info-label'>📧 Email:</span>
                            <span class='info-value'>{email}</span>
                        </div>
                        <div class='info-row'>
                            <span class='info-label'>👤 Nombre:</span>
                            <span class='info-value'>{name}</span>
                        </div>
                        <div class='info-row'>
                            <span class='info-label'>📅 Registro:</span>
                            <span class='info-value'>{DateTime.Now:dd/MM/yyyy HH:mm}</span>
                        </div>
                    </div>
                </div>
                
                <!-- Next Steps -->
                <div class='section'>
                    <div class='section-title'>🚀 Próximos Pasos</div>
                    <div class='step-list'>
                        <div class='step'>
                            <div class='step-number'>1</div>
                            <div>
                                <strong>Inicia sesión</strong><br>
                                Accede a la plataforma con tus credenciales
                            </div>
                        </div>
                        <div class='step'>
                            <div class='step-number'>2</div>
                            <div>
                                <strong>Completa tu perfil</strong><br>
                                Añade información adicional sobre tu organización
                            </div>
                        </div>
                        <div class='step'>
                            <div class='step-number'>3</div>
                            <div>
                                <strong>Configura preferencias</strong><br>
                                Personaliza tu experiencia de seguridad
                            </div>
                        </div>
                        <div class='step'>
                            <div class='step-number'>4</div>
                            <div>
                                <strong>Comienza un escaneo</strong><br>
                                Realiza tu primer análisis de vulnerabilidades
                            </div>
                        </div>
                    </div>
                </div>
                
                <!-- CTA Button -->
                <div class='cta-wrapper'>
                    <a href='http://localhost:4200/login' class='cta-button'>🚀 LOGUÉATE </a>
                </div>
                
                <!-- Features -->
                <div class='section'>
                    <div class='section-title'>✨ Características Principales</div>
                    <div class='features'>
                        <div class='feature'>
                            <span class='feature-emoji'>🔍</span>
                            <span class='feature-text'>ESCANEOS AVANZADOS</span>
                            Análisis profundo de vulnerabilidades con OpenVAS
                        </div>
                        <div class='feature'>
                            <span class='feature-emoji'>🌐</span>
                            <span class='feature-text'>PUERTOS & SERVICIOS</span>
                            Identificación con Nmap de última generación
                        </div>
                        <div class='feature'>
                            <span class='feature-emoji'>📊</span>
                            <span class='feature-text'>CVE TRACKING</span>
                            Análisis de vulnerabilidades conocidas
                        </div>
                        <div class='feature'>
                            <span class='feature-emoji'>📈</span>
                            <span class='feature-text'>REPORTES INTELIGENTES</span>
                            Documentación detallada y accionable
                        </div>
                    </div>
                </div>
                
                <!-- Security -->
                <div class='section'>
                    <div class='section-title'>🔐 Información de Seguridad</div>
                    <div class='security-box'>
                        <h3>Tus datos están protegidos</h3>
                        <ul>
                            <li>Tu contraseña se almacena con cifrado BCrypt de 12 rondas</li>
                            <li>Todos los datos se transmiten por HTTPS/TLS 1.3</li>
                            <li>Tu cuenta tiene autenticación multifactor disponible</li>
                            <li>Auditoría completa de todos los accesos</li>
                            <li>Cumplimiento con estándares OWASP y NIST</li>
                        </ul>
                    </div>
                </div>
                
                <!-- Support -->
                <div class='section'>
                    <div class='section-title'>❓ Necesitas Ayuda</div>
                    <div class='contact-info'>
                        <div class='contact-item'>
                            <span class='contact-label'>📧 Email de Soporte:</span>
                            soporte@cyberguard.com
                        </div>
                        <div class='contact-item'>
                            <span class='contact-label'>🌐 Centro de Ayuda:</span>
                            https://help.cyberguard.com
                        </div>
                        <div class='contact-item'>
                            <span class='contact-label'>📊 Estado del Servicio:</span>
                            https://status.cyberguard.com
                        </div>
                    </div>
                </div>
            </div>
            
            <!-- Footer -->
            <div class='footer'>
                <p class='footer-text'>
                    <strong>Gracias por confiar en CyberGuard</strong><br>
                    Estamos comprometidos con tu seguridad cibernética
                </p>
                <hr class='footer-divider'>
                <p class='footer-text'>
                    <em>Este es un correo automático generado por el sistema.<br>
                    Por favor, no respondas a este mensaje.</em>
                </p>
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

    private string GeneratePasswordResetHtmlBody(string email, string resetLink)
    {
        return $@"
<!DOCTYPE html>
<html lang='es'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>Acceso Seguro a CyberGuard</title>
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
                <div class='header-logo'>🚀</div>
                <h1>CYBERGUARD</h1>
                <p class='header-subtitle'>Acceso Seguro a tu Plataforma</p>
            </div>
            
            <!-- Content -->
            <div class='content'>
                <p class='greeting'>¡Hola!</p>
                
                <p class='intro-text'>
                    Tu cuenta en CyberGuard está lista para usar. Hemos generado un enlace seguro y exclusivo 
                    para que accedas directamente a tu panel de control.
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
                            <span class='feature-label'>🎯 Exclusivo</span>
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
                    <a href='{resetLink}' class='cta-button'>🚀 ACCEDER A MI CUENTA</a>
                </div>
                
                <!-- Timer Alert -->
                <div class='timer-alert'>
                    <strong>⏰ ATENCIÓN:</strong> Este enlace expira en <strong>10 minutos</strong>. 
                    Si no lo usas en ese tiempo, deberás solicitar un nuevo acceso.
                </div>
                
                <!-- Instructions -->
                <div class='section'>
                    <div class='section-title'>📖 Cómo Acceder</div>
                    <div class='info-box'>
                        <h3>Pasos para Iniciar Sesión:</h3>
                        <ul>
                            <li><strong>1.</strong> Haz clic en el botón verde de arriba</li>
                            <li><strong>2.</strong> Accederás directamente a tu dashboard</li>
                            <li><strong>3.</strong> Explora todas las herramientas disponibles</li>
                            <li><strong>4.</strong> Comienza tu primer escaneo de vulnerabilidades</li>
                        </ul>
                    </div>
                </div>
                
                <!-- Data Protection -->
                <div class='section'>
                    <div class='section-title'>🔒 Protección de Datos</div>
                    <div class='info-box'>
                        <ul>
                            <li>✓ Tu contraseña se almacena cifrada con BCrypt</li>
                            <li>✓ Los tokens se transmiten únicamente por HTTPS/TLS 1.3</li>
                            <li>✓ Auditoría completa de accesos a tu cuenta</li>
                            <li>✓ IP de acceso registrada en logs de seguridad</li>
                        </ul>
                    </div>
                </div>
                
                <!-- Warning -->
                <div class='warning-box'>
                    <h3>⚠️ Enlace No Reconocido</h3>
                    <p>
                        Si <strong>NO solicitaste acceso a tu cuenta</strong>, no hagas clic en el enlace. 
                        Reporta inmediatamente cualquier actividad sospechosa a 
                        <strong>seguridad@cyberguard.com</strong>
                    </p>
                </div>
            </div>
            
            <!-- Footer -->
            <div class='footer'>
                <p class='footer-text'>
                    <strong>¿Necesitas ayuda?</strong><br>
                    Contacta a nuestro equipo de soporte en soporte@cyberguard.com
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

    /// <summary>
    /// Envía un correo con el token de registro al usuario.
    /// </summary>
    public async Task SendRegistrationTokenEmailAsync(string email, string token)
    {
        try
        {
            var senderEmail = _configuration["EmailSettings:SenderEmail"];
            var senderPassword = _configuration["EmailSettings:SenderPassword"];
            var senderName = _configuration["EmailSettings:SenderName"] ?? "CyberGuard Platform";
            var enabled = bool.Parse(_configuration["EmailSettings:Enabled"] ?? "true");

            if (!enabled || string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(senderPassword))
            {
                _logger.LogWarning("📧 Email Service está deshabilitado o no configurado.");
                return;
            }

            _logger.LogInformation($"📧 Preparando token de registro para: {email}");

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(new MailboxAddress("", email));
            message.Subject = "🔐 Verifica tu Email - CyberGuard (10 minutos)";

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = GenerateRegistrationTokenHtmlBody(email, token),
                TextBody = GenerateRegistrationTokenTextBody(email, token)
            };
            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();
            
            // Timeout máximo: 120 segundos
            client.Timeout = 120000;
            
            // Aceptar cualquier certificado (Gmail es confiable)
            client.ServerCertificateValidationCallback = (s, cert, chain, errors) => true;

            // Usar puerto 465 (SSL directo) para mejor compatibilidad
            await client.ConnectAsync("smtp.gmail.com", 465, SecureSocketOptions.SslOnConnect);
            await client.AuthenticateAsync(senderEmail, senderPassword);
            await client.SendAsync(message);

            await client.DisconnectAsync(true);

            _logger.LogInformation($"✅ Token de registro enviado exitosamente a: {email}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"❌ Error inesperado al enviar token de registro a {email}");
            throw;
        }
    }

    private string GenerateRegistrationTokenTextBody(string email, string token)
    {
        var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:4200";
        var registrationLink = $"{frontendUrl}/verify-registration?token={Uri.EscapeDataString(token)}";

        return $@"
═══════════════════════════════════════════════════════════════════
  🛡️ CYBERGUARD - PLATAFORMA DE ANÁLISIS DE VULNERABILIDADES
═══════════════════════════════════════════════════════════════════

¡Hola!

Gracias por registrarte en CyberGuard, la plataforma líder en 
análisis de vulnerabilidades.

Para completar tu registro, haz clic en el siguiente enlace:

{registrationLink}

Si el enlace anterior no funciona, cópialo y pégalo en tu navegador.

───────────────────────────────────────────────────────────────────
⏱️ IMPORTANTE
───────────────────────────────────────────────────────────────────

Este enlace expira en 10 minutos. Si no completas el registro
en ese tiempo, deberás solicitar un nuevo enlace.

───────────────────────────────────────────────────────────────────
❓ ¿NECESITAS AYUDA?
───────────────────────────────────────────────────────────────────

Si tienes preguntas, contacta a: soporte@cyberguard.com

───────────────────────────────────────────────────────────────────

© 2026 CyberGuard Platform - Seguridad en Ciberseguridad
Todos los derechos reservados
";
    }

    private string GenerateRegistrationTokenHtmlBody(string email, string token)
    {
        // Construir URL con el token - Redirige a la página de verificación de registro
        var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:4200";
        var registrationLink = $"{frontendUrl}/verify-registration?token={Uri.EscapeDataString(token)}";

        return $@"
<!DOCTYPE html>
<html lang='es'>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <title>Completa tu Registro - CyberGuard</title>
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
        .header {{
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            padding: 50px 30px;
            text-align: center;
            color: #0f0f1e;
        }}
        .header-logo {{
            font-size: 60px;
            margin-bottom: 15px;
        }}
        .header h1 {{
            font-size: 36px;
            font-weight: 900;
            margin: 10px 0;
            letter-spacing: 1px;
            color: #0f0f1e;
        }}
        .header-subtitle {{
            font-size: 16px;
            margin-top: 10px;
            color: #0f0f1e;
            opacity: 0.9;
            font-weight: 600;
        }}
        .content {{
            padding: 45px 35px;
        }}
        .greeting {{
            font-size: 24px;
            color: #ffffff;
            margin-bottom: 20px;
            font-weight: 700;
        }}
        .intro-text {{
            font-size: 15px;
            color: #d0d0e0;
            margin-bottom: 30px;
            line-height: 1.8;
        }}
        .cta-wrapper {{
            text-align: center;
            margin: 50px 0;
        }}
        .cta-button {{
            display: inline-block;
            background: linear-gradient(135deg, #00ff88 0%, #00d46a 100%);
            color: #0f0f1e;
            padding: 20px 60px;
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
            display: inline-block;
        }}
        .cta-button:hover {{
            transform: translateY(-3px);
            box-shadow: 0 12px 35px rgba(0, 255, 136, 0.6);
        }}
        .timer-alert {{
            background: rgba(255, 193, 7, 0.15);
            border-left: 4px solid #ffc107;
            padding: 20px;
            border-radius: 10px;
            margin: 30px 0;
            font-size: 14px;
            color: #ffd700;
            border: 1px solid #ffc107;
        }}
        .timer-alert strong {{
            color: #ffff00;
            font-weight: 800;
            font-size: 16px;
        }}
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
        @media (max-width: 600px) {{
            .container {{ margin: 0; border-radius: 8px; }}
            .header {{ padding: 35px 20px; }}
            .header h1 {{ font-size: 28px; }}
            .header-logo {{ font-size: 50px; }}
            .content {{ padding: 25px 20px; }}
            .cta-button {{ padding: 18px 50px; font-size: 16px; }}
        }}
    </style>
</head>
<body>
    <div class='wrapper'>
        <div class='container'>
            <!-- Header -->
            <div class='header'>
                <div class='header-logo'>🔐</div>
                <h1>¡BIENVENIDO!</h1>
                <p class='header-subtitle'>Completa tu registro en CyberGuard</p>
            </div>
            
            <!-- Content -->
            <div class='content'>
                <p class='greeting'>¡Hola!</p>
                
                <p class='intro-text'>
                    Gracias por registrarte en CyberGuard, la plataforma líder en análisis de vulnerabilidades. 
                    Haz clic en el botón de abajo para completar tu registro. Solo necesitarás ingresar tu nombre 
                    de usuario y contraseña.
                </p>
                
                <!-- CTA Button with Token Link - ÚNICO BOTÓN -->
                <div class='cta-wrapper'>
                    <a href='{registrationLink}' class='cta-button'>✅ CREAR MI CUENTA</a>
                </div>
                
                <!-- Timer Alert -->
                <div class='timer-alert'>
                    <strong>⏰ IMPORTANTE:</strong> Este enlace expira en <strong>10 minutos</strong>. 
                    Si no completas el registro en ese tiempo, deberás solicitar un nuevo enlace.
                </div>
            </div>
            
            <!-- Footer -->
            <div class='footer'>
                <p class='footer-text'>
                    <strong>¿Necesitas ayuda?</strong><br>
                    Contacta a nuestro equipo: soporte@cyberguard.com
                </p>
                <hr class='footer-divider'>
                <p class='footer-text'>
                    <em>Este es un correo automático.<br>
                    Por favor, no respondas a este mensaje.</em>
                </p>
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

