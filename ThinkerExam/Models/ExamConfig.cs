using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ThinkerExam.Models;

public class ExamConfig
{
    public string ExamName { get; set; } = "EE186 Exam";
    public string ExitPasswordHash { get; set; } = Sha256("ee186exam");
    public List<string> AllowedProcessNames { get; set; } = new()
    {
        "STM32CubeIDE", "STM32CubeMX", "STM32CubeProgrammer",
        "javaw", "java",
        "AcroRd32", "Acrobat", "SumatraPDF",
        "explorer", "ThinkerExam"
    };

    private static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ThinkerExam", "examconfig.json");

    public static ExamConfig Load()
    {
        if (!File.Exists(ConfigPath))
            return new ExamConfig();

        try
        {
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<ExamConfig>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new ExamConfig();
        }
        catch
        {
            return new ExamConfig();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(ConfigPath, json);
    }

    public bool VerifyPassword(string input) => Sha256(input) == ExitPasswordHash;

    public void SetPassword(string newPassword) => ExitPasswordHash = Sha256(newPassword);

    public static string Sha256(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLower();
}
