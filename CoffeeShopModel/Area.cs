///////////////////////////////////////////////////////////
//  Area.cs
//  Khu vực ngồi (Sân vườn, Phòng lạnh...) — mỗi khu vực có 1 mức phụ thu cố định.
///////////////////////////////////////////////////////////

using System;

namespace CoffeeShopModel {
    public class Area {

        private long    areaID;
        private string  name;
        private decimal zoneSurcharge; // phụ thu cố định (VNĐ) khi khách ngồi khu vực này

        public Area() {
            // areaID = 0 mặc định — để Database tự sinh (IDENTITY column).
            zoneSurcharge = 0;
        }

        public Area(string name, decimal zoneSurcharge) : this() {
            UpdateInfo(name, zoneSurcharge);
        }

        public void UpdateInfo(string newName, decimal newZoneSurcharge) {
            if (string.IsNullOrWhiteSpace(newName))
                throw new ArgumentException("Tên khu vực không được để trống.");
            if (newZoneSurcharge < 0)
                throw new ArgumentException("Phụ thu khu vực không được âm.");
            name          = newName;
            zoneSurcharge = newZoneSurcharge;
        }

        // Getters
        public long    GetAreaID()       => areaID;
        public string  GetName()         => name;
        public decimal GetZoneSurcharge() => zoneSurcharge;

    }//end Area
}//end namespace CoffeeShopModel
