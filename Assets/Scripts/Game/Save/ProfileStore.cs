using System;
using System.IO;
using DramaPuzzle.Core.Economy;

namespace DramaPuzzle.Game.Save
{
    /// <summary>
    /// Lưu profile trên máy (GDD §7.1). Ghi file tạm rồi thay để không hỏng file khi tắt ngang.
    /// File hỏng → giữ bản .corrupt để kiểm tra, trả profile mới (không crash).
    /// </summary>
    public sealed class ProfileStore
    {
        public const string FileName = "profile.json";
        readonly string dir;

        public ProfileStore(string directory) { dir = directory; }

        string PathOf(string suffix = "") => System.IO.Path.Combine(dir, FileName + suffix);

        public PlayerProfile Load()
        {
            var path = PathOf();
            if (!File.Exists(path)) return Wallet.NewProfile();
            try
            {
                return ProfileSerializer.FromJson(File.ReadAllText(path));
            }
            catch (Exception)
            {
                File.Copy(path, PathOf(".corrupt"), true);
                return Wallet.NewProfile();
            }
        }

        public void Save(PlayerProfile profile)
        {
            Directory.CreateDirectory(dir);
            var path = PathOf();
            var tmp = PathOf(".tmp");
            File.WriteAllText(tmp, ProfileSerializer.ToJson(profile));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
