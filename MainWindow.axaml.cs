using Avalonia.Controls;
using System.Security.Cryptography;
using System.Text;
using System.IO;
using System;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using System.Linq;
using Avalonia.Platform.Storage;
using ImageMagick;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace PasswordManager;

public partial class MainWindow : Window
{
    private string? selectedImagePathStore;
    private string? selectedImagePathRetrieve;
    private byte[]? masterPasswordSalt;
    private byte[]? masterPasswordHash;

    public MainWindow()
    {
        InitializeComponent();
        LoadMasterPassword();
        UpdateMasterPasswordStatus();
        SelectImageStoreButton.Click += SelectImageStoreButton_Click;
        StoreButton.Click += StoreButton_Click;
        SelectImageRetrieveButton.Click += SelectImageRetrieveButton_Click;
        RetrieveButton.Click += RetrieveButton_Click;
        CopyButton.Click += CopyButton_Click;
        UpdateMasterPasswordButton.Click += UpdateMasterPasswordButton_Click;
    }

    private async void SelectImageStoreButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Image",
            AllowMultiple = false,
            FileTypeFilter = new[] { FilePickerFileTypes.ImageAll }
        });
        if (files.Count > 0)
        {
            selectedImagePathStore = files[0].Path.LocalPath;
            SelectedImageStoreText.Text = Path.GetFileName(selectedImagePathStore);
        }
    }

    private async void SelectImageRetrieveButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Image",
            AllowMultiple = false,
            FileTypeFilter = new[] { FilePickerFileTypes.ImageAll }
        });
        if (files.Count > 0)
        {
            selectedImagePathRetrieve = files[0].Path.LocalPath;
            SelectedImageRetrieveText.Text = Path.GetFileName(selectedImagePathRetrieve);
        }
    }

    private void StoreButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (masterPasswordHash == null)
        {
            StoreStatusText.Text = "Please set a master password in Settings first.";
            return;
        }
        if (string.IsNullOrEmpty(selectedImagePathStore) || string.IsNullOrEmpty(MasterPasswordStoreTextBox.Text) || string.IsNullOrEmpty(PasswordTextBox.Text))
        {
            StoreStatusText.Text = "Please select an image, enter master password, and enter a password.";
            return;
        }
        if (!VerifyMasterPassword(MasterPasswordStoreTextBox.Text))
        {
            StoreStatusText.Text = "Incorrect master password.";
            return;
        }

        try
        {
            string encrypted = Encrypt(PasswordTextBox.Text, MasterPasswordStoreTextBox.Text);
            WriteToExif(selectedImagePathStore, encrypted);
            StoreStatusText.Text = "Password stored successfully.";
            _ = Task.Run(async () =>
            {
                await Task.Delay(2000);
                Dispatcher.UIThread.Post(() => StoreStatusText.Text = "");
            });
        }
        catch (Exception ex)
        {
            StoreStatusText.Text = $"Error: {ex.Message}";
        }
    }

    private void RetrieveButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (masterPasswordHash == null)
        {
            RetrieveStatusText.Text = "Please set a master password in Settings first.";
            return;
        }
        if (string.IsNullOrEmpty(selectedImagePathRetrieve) || string.IsNullOrEmpty(MasterPasswordRetrieveTextBox.Text))
        {
            RetrieveStatusText.Text = "Please select an image and enter master password.";
            return;
        }
        if (!VerifyMasterPassword(MasterPasswordRetrieveTextBox.Text))
        {
            RetrieveStatusText.Text = "Incorrect master password.";
            RetrievedPasswordText.Text = "";
            CopyButton.IsEnabled = false;
            return;
        }

        try
        {
            string? data = ReadFromExif(selectedImagePathRetrieve);
            if (data == null)
            {
                RetrieveStatusText.Text = "No password found in this image.";
                RetrievedPasswordText.Text = "";
                CopyButton.IsEnabled = false;
                return;
            }
            string password = Decrypt(data, MasterPasswordRetrieveTextBox.Text);
            RetrievedPasswordText.Text = password;
            CopyButton.IsEnabled = true;
            RetrieveStatusText.Text = "Password retrieved successfully.";
        }
        catch (Exception ex)
        {
            RetrieveStatusText.Text = $"Error: {ex.Message}";
            RetrievedPasswordText.Text = "";
            CopyButton.IsEnabled = false;
        }
    }

    private async void CopyButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(RetrievedPasswordText.Text))
        {
            await this.Clipboard!.SetTextAsync(RetrievedPasswordText.Text);
        }
    }

    private string Encrypt(string plainText, string masterPassword)
    {
        using (var deriveBytes = new Rfc2898DeriveBytes(masterPassword, 16, 10000, HashAlgorithmName.SHA256))
        {
            byte[] salt = deriveBytes.Salt;
            byte[] key = deriveBytes.GetBytes(32); // 256-bit key
            byte[] iv = deriveBytes.GetBytes(16); // 128-bit IV

            using (Aes aes = Aes.Create())
            {
                aes.Key = key;
                aes.IV = iv;

                using (var encryptor = aes.CreateEncryptor())
                using (var ms = new MemoryStream())
                using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                using (var sw = new StreamWriter(cs))
                {
                    sw.Write(plainText);
                    sw.Close();
                    string encrypted = Convert.ToBase64String(ms.ToArray());
                    string saltBase64 = Convert.ToBase64String(salt);
                    return saltBase64 + ":" + encrypted;
                }
            }
        }
    }

    private string Decrypt(string data, string masterPassword)
    {
        string[] parts = data.Split(':');
        if (parts.Length != 2)
        {
            throw new FormatException("Invalid encrypted data format.");
        }
        byte[] salt = Convert.FromBase64String(parts[0]);
        byte[] cipherBytes = Convert.FromBase64String(parts[1]);

        using (var deriveBytes = new Rfc2898DeriveBytes(masterPassword, salt, 10000, HashAlgorithmName.SHA256))
        {
            byte[] key = deriveBytes.GetBytes(32);
            byte[] iv = deriveBytes.GetBytes(16);

            using (Aes aes = Aes.Create())
            {
                aes.Key = key;
                aes.IV = iv;

                using (var decryptor = aes.CreateDecryptor())
                using (var ms = new MemoryStream(cipherBytes))
                using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read))
                using (var sr = new StreamReader(cs))
                {
                    return sr.ReadToEnd();
                }
            }
        }
    }

    private void WriteToExif(string imagePath, string data)
    {
        using (var image = new MagickImage(imagePath))
        {
            var profile = image.GetExifProfile() ?? new ExifProfile();
            profile.SetValue(ExifTag.ImageDescription, data);
            image.SetProfile(profile);
            image.Write(imagePath);
        }
    }

    private string? ReadFromExif(string imagePath)
    {
        var directories = ImageMetadataReader.ReadMetadata(imagePath);
        var exifDir = directories.OfType<ExifIfd0Directory>().FirstOrDefault();
        if (exifDir != null && exifDir.ContainsTag(ExifDirectoryBase.TagImageDescription))
        {
            return exifDir.GetString(ExifDirectoryBase.TagImageDescription);
        }
        return null;
    }

    private void LoadMasterPassword()
    {
        string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "master.hash");
        if (File.Exists(configPath))
        {
            string[] lines = File.ReadAllLines(configPath);
            if (lines.Length > 0)
            {
                string[] parts = lines[0].Split(':');
                if (parts.Length == 2)
                {
                    masterPasswordSalt = Convert.FromBase64String(parts[0]);
                    masterPasswordHash = Convert.FromBase64String(parts[1]);
                }
            }
        }
    }

    private void SaveMasterPassword(byte[] salt, byte[] hash)
    {
        string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "master.hash");
        string data = Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(hash);
        File.WriteAllText(configPath, data);
        masterPasswordSalt = salt;
        masterPasswordHash = hash;
        UpdateMasterPasswordStatus();
    }

    private void UpdateMasterPasswordStatus()
    {
        if (masterPasswordHash != null)
        {
            MasterPasswordStatusText.Text = "Master password status: Set";
        }
        else
        {
            MasterPasswordStatusText.Text = "Master password status: Not set";
        }
    }

    private bool VerifyMasterPassword(string password)
    {
        if (masterPasswordSalt == null || masterPasswordHash == null)
        {
            return false;
        }
        using (var deriveBytes = new Rfc2898DeriveBytes(password, masterPasswordSalt, 10000, HashAlgorithmName.SHA256))
        {
            byte[] computedHash = deriveBytes.GetBytes(32);
            return computedHash.SequenceEqual(masterPasswordHash);
        }
    }

    private void UpdateMasterPasswordButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        string oldPassword = OldMasterPasswordTextBox.Text ?? "";
        string newPassword = NewMasterPasswordTextBox.Text;
        string confirmPassword = ConfirmNewMasterPasswordTextBox.Text;

        if (string.IsNullOrEmpty(newPassword) || newPassword != confirmPassword)
        {
            SettingsStatusText.Text = "New passwords do not match or are empty.";
            return;
        }

        if (masterPasswordHash != null && !VerifyMasterPassword(oldPassword))
        {
            SettingsStatusText.Text = "Old master password is incorrect.";
            return;
        }

        // Generate new salt and hash
        using (var deriveBytes = new Rfc2898DeriveBytes(newPassword, 16, 10000, HashAlgorithmName.SHA256))
        {
            byte[] salt = deriveBytes.Salt;
            byte[] hash = deriveBytes.GetBytes(32);
            SaveMasterPassword(salt, hash);
            SettingsStatusText.Text = "Master password updated successfully. Note: Changing the master password will make previously stored passwords inaccessible.";
            OldMasterPasswordTextBox.Text = "";
            NewMasterPasswordTextBox.Text = "";
            ConfirmNewMasterPasswordTextBox.Text = "";
        }
    }
}