using System.Windows.Forms;
using System.Drawing;
class WallFixture {
 [System.STAThread] static void Main(){
  Application.Run(new Form{Text="Test wallpaper",FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,
   Bounds=Screen.PrimaryScreen.Bounds,BackColor=Color.FromArgb(30,80,220)});
 }
}
