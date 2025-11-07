# HiddenKey - Password Manager

HiddenKey is a password manager application that securely stores passwords within image files using EXIF metadata. The app encrypts passwords and embeds them into the metadata of selected images, allowing for discreet storage and retrieval.

## Features

- **Store Passwords**: Select an image and enter a password to encrypt and store it in the image's EXIF data.
- **Retrieve Passwords**: Select an image to decrypt and display the stored password.
- **Copy to Clipboard**: Easily copy retrieved passwords to the clipboard.
- **Dark Mode UI**: Modern dark-themed interface built with Avalonia.
- **Cross-Platform**: Runs on Windows, macOS, and Linux.

## How It Works

1. **Setting Master Password**:
   - On first run, go to Settings tab and set a master password. This password is hashed and stored securely.
   - The master password can be changed later, but note that changing it will make previously stored passwords inaccessible.

2. **Storing a Password**:
   - Select an image file.
   - Enter the master password (verified against stored hash).
   - Enter the password to store.
   - Click "Store Password" to derive encryption keys from the master password using PBKDF2, encrypt the password with AES-256, and embed the salt and encrypted data into the image's EXIF metadata.
   - A success message appears briefly and then disappears.

3. **Retrieving a Password**:
   - Select the image containing the stored password.
   - Enter the master password (verified).
   - Click "Retrieve Password" to read the EXIF data, derive the keys, decrypt the password, and display it.
   - Use "Copy Password" to copy it to the clipboard.

Passwords are encrypted using AES-256 with keys derived from the master password via PBKDF2 (10000 iterations, SHA-256). The salt is stored alongside the encrypted data in the ImageDescription EXIF tag. The master password hash is stored in a local config file.

## Technologies Used

- **.NET 8**: The runtime framework.
- **Avalonia UI**: Cross-platform UI framework for building the desktop application.
- **ImageMagick**: For reading and writing EXIF metadata in images.
- **MetadataExtractor**: For parsing EXIF data from images.
- **AES Encryption**: For securing passwords before storage.

## Building and Running

1. Ensure you have .NET 8 SDK installed.
2. Clone or download the project.
3. Run `dotnet build` to build the project.
4. Run `dotnet run` to start the application.

## Security Note

This app uses PBKDF2 for key derivation from a user-provided master password, with the master password hash stored locally. Changing the master password will invalidate access to previously stored passwords. Ensure the master password is memorable and secure; if forgotten, stored passwords cannot be recovered. Images containing passwords should be stored securely.</content>
