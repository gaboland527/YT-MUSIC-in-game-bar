using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;

namespace GameBarWidgetInstaller;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new InstallerForm());
    }
}

internal sealed class InstallerForm : Form
{
    private readonly Label _status;
    private readonly Button _installButton;

    public InstallerForm()
    {
        Text = "YouTube Music para Xbox Game Bar";
        Width = 480;
        Height = 250;
        MinimumSize = new Size(480, 250);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;

        var title = new Label
        {
            Text = "Instalar YouTube Music en Game Bar",
            Font = new Font("Segoe UI", 15, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(24, 22)
        };
        var description = new Label
        {
            Text = "Instala el widget en esta PC. Luego pulsa Win+G y búscalo en la galería de widgets.",
            Font = new Font("Segoe UI", 10),
            Location = new Point(26, 70),
            Size = new Size(410, 52)
        };
        _status = new Label
        {
            Text = "Listo para instalar.",
            Font = new Font("Segoe UI", 9),
            AutoEllipsis = true,
            Location = new Point(26, 132),
            Size = new Size(410, 24)
        };
        _installButton = new Button
        {
            Text = "Instalar",
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            Size = new Size(120, 38),
            Location = new Point(316, 165)
        };
        _installButton.Click += InstallButton_Click;

        Controls.AddRange([title, description, _status, _installButton]);
    }

    private async void InstallButton_Click(object? sender, EventArgs e)
    {
        _installButton.Enabled = false;
        Cursor = Cursors.WaitCursor;

        string? extractionPath = null;
        try
        {
            _status.Text = "Preparando el widget...";
            extractionPath = Path.Combine(Path.GetTempPath(), "YouTubeMusicGameBar-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(extractionPath);

            await ExtractPayloadAsync(extractionPath);

            var packagePath = Directory.GetFiles(extractionPath, "*.msix", SearchOption.AllDirectories).SingleOrDefault()
                ?? throw new InvalidOperationException("No se encontró el paquete del widget.");
            var certificatePath = Directory.GetFiles(extractionPath, "*.cer", SearchOption.AllDirectories).SingleOrDefault()
                ?? throw new InvalidOperationException("No se encontró el certificado del paquete.");
            var dependencyPaths = Directory.Exists(Path.Combine(extractionPath, "Dependencies", "x64"))
                ? Directory.GetFiles(Path.Combine(extractionPath, "Dependencies", "x64"), "*.appx")
                : [];

            _status.Text = "Instalando el widget...";
            await InstallPackageAsync(packagePath, certificatePath, dependencyPaths);

            _status.Text = "Instalación completada.";
            MessageBox.Show(
                this,
                "YouTube Music quedó instalado. Pulsa Win+G y abre el widget desde la galería.",
                "Instalación completada",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            _status.Text = "No se pudo completar la instalación.";
            MessageBox.Show(
                this,
                exception.Message,
                "Error de instalación",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            _installButton.Enabled = true;
        }
        finally
        {
            Cursor = Cursors.Default;
            if (extractionPath is not null && Directory.Exists(extractionPath))
            {
                Directory.Delete(extractionPath, recursive: true);
            }
        }
    }

    private static async Task ExtractPayloadAsync(string destination)
    {
        const string resourceName = "Payload.zip";
        await using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("El instalador no incluye el paquete del widget.");
        using var archive = new ZipArchive(resource, ZipArchiveMode.Read);
        archive.ExtractToDirectory(destination);
    }

    private static async Task InstallPackageAsync(string packagePath, string certificatePath, string[] dependencyPaths)
    {
        using var certificate = X509CertificateLoader.LoadCertificateFromFile(certificatePath);
        foreach (var storeName in new[] { StoreName.Root, StoreName.TrustedPeople })
        {
            using var store = new X509Store(storeName, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadWrite);
            if (!store.Certificates
                    .Find(X509FindType.FindByThumbprint, certificate.Thumbprint, validOnly: false)
                    .Cast<X509Certificate2>()
                    .Any())
            {
                store.Add(certificate);
            }
        }

        var dependencies = dependencyPaths.Select(ReadDependencyIdentity).ToArray();
        var dependencyList = "@(" + string.Join(", ", dependencies.Select(dependency =>
            "@{Path=" + PowerShellQuote(dependency.Path)
            + ";Name=" + PowerShellQuote(dependency.Name)
            + ";Version=" + PowerShellQuote(dependency.Version.ToString())
            + ";Architecture=" + PowerShellQuote(dependency.Architecture) + "}")) + ")";
        var packageArgument = PowerShellQuote(packagePath);
        var command = "$ErrorActionPreference='Stop'; $requiredDependencies=" + dependencyList
            + "; $dependenciesToInstall=@(); foreach($dependency in $requiredDependencies) { "
            + "$installed=Get-AppxPackage -Name $dependency.Name -ErrorAction SilentlyContinue | "
            + "Where-Object { $_.Architecture -eq $dependency.Architecture -and "
            + "[version]$_.Version -ge [version]$dependency.Version } | Select-Object -First 1; "
            + "if(-not $installed) { $dependenciesToInstall += $dependency.Path } }; "
            + "if($dependenciesToInstall.Count -gt 0) { "
            + "Add-AppxPackage -Path " + packageArgument + " -DependencyPath $dependenciesToInstall -ForceApplicationShutdown "
            + "} else { Add-AppxPackage -Path " + packageArgument + " -ForceApplicationShutdown }; "
            + "Get-Process GameBar, GameBarFTServer -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue";

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                Arguments = "-NoLogo -NoProfile -NonInteractive -WindowStyle Hidden -Command \"" + command + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        if (!process.Start())
        {
            throw new InvalidOperationException("No se pudo iniciar el servicio de instalación de Windows.");
        }

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        var output = await outputTask;
        var error = await errorTask;
        if (process.ExitCode != 0)
        {
            var details = string.IsNullOrWhiteSpace(error) ? output : error;
            throw new InvalidOperationException(
                "Windows no pudo instalar el widget. Comprueba que Xbox Game Bar esté actualizado e inténtalo otra vez."
                + (string.IsNullOrWhiteSpace(details) ? string.Empty : Environment.NewLine + details.Trim()));
        }
    }

    private static PackageDependency ReadDependencyIdentity(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var manifestEntry = archive.GetEntry("AppxManifest.xml")
            ?? throw new InvalidDataException($"No se encontró el manifiesto en {Path.GetFileName(path)}.");
        using var manifestStream = manifestEntry.Open();
        var identity = XDocument.Load(manifestStream).Root?
            .Elements()
            .FirstOrDefault(element => element.Name.LocalName == "Identity")
            ?? throw new InvalidDataException($"El paquete {Path.GetFileName(path)} no tiene identidad.");
        var name = (string?)identity.Attribute("Name")
            ?? throw new InvalidDataException($"Falta el nombre del paquete {Path.GetFileName(path)}.");
        var version = Version.Parse((string?)identity.Attribute("Version")
            ?? throw new InvalidDataException($"Falta la versión del paquete {Path.GetFileName(path)}."));
        var architecture = (string?)identity.Attribute("ProcessorArchitecture")
            ?? throw new InvalidDataException($"Falta la arquitectura del paquete {Path.GetFileName(path)}.");
        return new PackageDependency(path, name, version, architecture);
    }

    private static string PowerShellQuote(string value) => "'" + value.Replace("'", "''") + "'";

    private sealed record PackageDependency(string Path, string Name, Version Version, string Architecture);
}
