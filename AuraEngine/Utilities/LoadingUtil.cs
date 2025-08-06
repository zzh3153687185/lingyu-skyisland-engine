using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace AuraEngine.Utilities
{
    public static class LoadingUtil
    {
        /// <summary>
        /// Compiles a .fx file into a .mgfxo file using mgfxc.
        /// </summary>
        /// <param name="fxFilePath">The path to the .fx file.</param>
        /// <param name="outputFilePath">The desired path for the .mgfxo file.</param>
        /// <param name="mgfxcPath">The path to the mgfxc executable (optional, if not in PATH).</param>
        /// <returns>True if the compilation is successful, otherwise false.</returns>
        private static Exception? CompileShader(string fxFilePath, string outputFilePath, string mgfxcPath = "mgfxc")
        {
            try
            {
                // Check if the .fx file exists
                if (!File.Exists(fxFilePath))
                {
                    return new FileNotFoundException(".fx file not found at: " + fxFilePath);
                }

                // Build the command-line arguments
                string arguments = $"\"{fxFilePath}\" \"{outputFilePath}\" /Profile:OpenGL";

                // Set up the process to execute mgfxc
                Process process = new()
                {
                    StartInfo = new ProcessStartInfo()
                    {
                        FileName = mgfxcPath,
                        Arguments = arguments,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                // Start the process
                try
                {
                    process.Start();
                }
                catch (Exception)
                {
                    // cannot start process. try download mgfxc.
                    try
                    {
                        Exception? ex2 = InstallMgfxc();
                        if (ex2 != null) return ex2;
                        return CompileShader(fxFilePath, outputFilePath, mgfxcPath);
                    }
                    catch (Exception ex2)
                    {
                        return ex2;
                    }
                }
                // Capture output and errors 
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                // Check for errors
                if (!string.IsNullOrEmpty(error))
                {
                    return new InvalidOperationException(error);
                }

                // Check exit code
                if (process.ExitCode != 0)
                {
                    return new InvalidOperationException("mgfxc exited with code: " + process.ExitCode);
                }

                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }
        private static Exception? InstallMgfxc()
        {
            try
            {
                // run command: dotnet tool install 
                Process process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "dotnet",
                        Arguments = "tool install -g dotnet-mgfxc",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                Console.WriteLine(output);

                return process.ExitCode == 0 ? null : new Exception(output);
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        public static string GetFileHash(string filePath)
        {
            using SHA256 sha256Hash = SHA256.Create();

            byte[] bytes = File.ReadAllBytes(filePath);
            byte[] hashBytes = sha256Hash.ComputeHash(bytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
        }

        public static string? ReadPreviousHash(string hashFile)
        {
            if (File.Exists(hashFile))
            {
                return File.ReadAllText(hashFile).Trim();
            }
            return null;
        }

        public static void SaveCurrentHash(string hashFile, string currentHash)
        {
            File.WriteAllText(hashFile, currentHash);
        } 

        private const string _shaderFolder = "Tmp";

        public static Effect LoadEffect(string path)
        {
            if (!Path.HasExtension(path)) path += ".fx";
            string fileName = Path.GetFileName(path);
            string outputName = Path.GetFileNameWithoutExtension(fileName) + ".mfgxo";
            string hashName = Path.GetFileNameWithoutExtension(fileName) + ".hash";
            string outputPath = Path.GetFullPath(Path.Combine(_shaderFolder, outputName));
            string hashPath = Path.GetFullPath(Path.Combine(_shaderFolder, hashName));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? throw new FileNotFoundException($"The directory of file {outputPath} does not exist"));

            string currentHash = GetFileHash(path);
            string? previousHash = ReadPreviousHash(hashPath);

            if (currentHash == previousHash)
                return new Effect(Global.Device, File.ReadAllBytes(outputPath));

            Exception? ex = CompileShader(path, outputPath);
            if (ex != null) throw ex;

            SaveCurrentHash(hashPath, currentHash);

            return new Effect(Global.Device, File.ReadAllBytes(outputPath));
        }
    }
}
