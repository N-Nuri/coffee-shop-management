///////////////////////////////////////////////////////////
//  Table.cs
//  Bàn — thuộc 1 Khu vực (Area). Order tham chiếu Table để suy ra phụ thu khu vực.
///////////////////////////////////////////////////////////

using System;

namespace CoffeeShopModel {
    public class Table {

        private long   tableID;
        private string name; // vd: "Bàn 1"
        private Area   area;

        public Table() {
            // tableID = 0 mặc định — để Database tự sinh (IDENTITY column).
        }

        public Table(string name, Area area) : this() {
            UpdateInfo(name, area);
        }

        public void UpdateInfo(string newName, Area newArea) {
            if (string.IsNullOrWhiteSpace(newName))
                throw new ArgumentException("Tên bàn không được để trống.");
            name = newName;
            area = newArea ?? throw new ArgumentNullException(nameof(newArea));
        }

        // Getters
        public long   GetTableID() => tableID;
        public string GetName()    => name;
        public Area   GetArea()    => area;

    }//end Table
}//end namespace CoffeeShopModel
