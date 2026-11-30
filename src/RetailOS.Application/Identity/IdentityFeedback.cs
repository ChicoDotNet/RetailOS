namespace RetailOS.Application.Identity;

public enum IdentityNoticeKind { Info, Success, Warning, Error }
public sealed record IdentityNotice(IdentityNoticeKind Kind, string Title, string Message);

public static class IdentityFeedback
{
    /// <summary>Maps a login outcome to a user-facing notice without disclosing credentials.</summary>
    public static IdentityNotice Login(LoginStatus status, bool authorized) => status switch
    {
        LoginStatus.Success when authorized => new(IdentityNoticeKind.Success, "Sesión iniciada", "Credenciales y permisos locales verificados."),
        LoginStatus.Success => new(IdentityNoticeKind.Error, "Sesión no confirmada", "Las credenciales fueron aceptadas, pero la sesión no pudo verificarse. Reintenta la conexión local."),
        LoginStatus.Locked => new(IdentityNoticeKind.Warning, "Acceso temporalmente bloqueado", "Espera 15 minutos antes de volver a intentar."),
        LoginStatus.NotProvisioned => new(IdentityNoticeKind.Error, "Sucursal no configurada", "No se encontró la configuración persistida. Verifica el almacenamiento local."),
        _ => new(IdentityNoticeKind.Warning, "No se pudo iniciar sesión", "Revisa el usuario y la contraseña.")
    };

    /// <summary>Maps provisioning and persistence outcomes to a user-facing notice.</summary>
    public static IdentityNotice Provision(bool created, bool persisted) => (created, persisted) switch
    {
        (true, true) => new(IdentityNoticeKind.Success, "Sucursal configurada", "Configuración confirmada en SQLite. Inicia sesión con tu contraseña."),
        (false, true) => new(IdentityNoticeKind.Warning, "Sucursal ya configurada", "Se conserva la configuración existente. Inicia sesión con el usuario original."),
        _ => new(IdentityNoticeKind.Error, "Configuración no confirmada", "No se encontró la instalación persistida. Reintenta la conexión local; no borres la base de datos.")
    };

    /// <summary>Maps a validation exception to safe user-facing feedback.</summary>
    public static IdentityNotice Validation(ArgumentException exception) =>
        new(IdentityNoticeKind.Warning, "Datos no válidos", exception.ParamName?.ToLowerInvariant() switch
        {
            "password" => "La contraseña requiere de 15 a 128 caracteres y no puede contener solo espacios.",
            "username" => "El usuario requiere de 3 a 64 letras ASCII, números, puntos, guiones o guiones bajos.",
            "company" => "Escribe un nombre de empresa de 1 a 100 caracteres.",
            "branch" => "Escribe un nombre de sucursal de 1 a 100 caracteres.",
            _ => "Revisa los datos requeridos y vuelve a intentar."
        });
}
