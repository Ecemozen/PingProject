using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace Ping
{
    public partial class Form1 : Form
    {
        private System.Windows.Forms.Timer timerPing;
        private bool isPingRunning = false;
        private readonly SemaphoreSlim pingLock = new SemaphoreSlim(1, 1);

        public Form1()
        {
            InitializeComponent();

            // Timer ayarları kod tarafında güvenli şekilde yapılıyor
            timerPing = new System.Windows.Forms.Timer();
            timerPing.Interval = 5000; // 5 saniye
            timerPing.Tick += TimerPing_Tick;
        }

        private void btnStop_Click(object sender, EventArgs e)
        {
            isPingRunning = false;
            timerPing.Stop();
            btnStart.Enabled = true;
            txtIpList.Enabled = true;
        }

        private void btnStart_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtIpList.Text))
            {
                MessageBox.Show("Lütfen pinglecek en az bir IP adresi girin!", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            isPingRunning = true;
            btnStart.Enabled = false;
            txtIpList.Enabled = false;

            // İlk başlatmada hemen tetikle
            _ = PingAllAddressesAsync();

            timerPing.Start();

        }
        private async void TimerPing_Tick(object sender, EventArgs e)
        {
            if (!isPingRunning) return;
            await PingAllAddressesAsync();
        }
        private async Task PingAllAddressesAsync()
        {
            // Eğer önceki ping turu hala devam ediyorsa, yeni timer tick'i üst üste binmez, atlar.
            if (!await pingLock.WaitAsync(0))
            {
                return;
            }

            try
            {
                string[] ipAddresses = txtIpList.Lines;
                List<Task> pingTasks = new List<Task>();

                foreach (string rawIp in ipAddresses)
                {
                    string ip = rawIp.Trim();
                    if (string.IsNullOrEmpty(ip)) continue;

                    pingTasks.Add(SendPingAndLogAsync(ip));
                }

                // Tüm IP'lerin ping işleminin bitmesini güvenli bir şekilde bekle
                await Task.WhenAll(pingTasks);
            }
            finally
            {
                pingLock.Release();
            }
        }
        private async Task SendPingAndLogAsync(string ipAddress)
        {
            try
            {
                System.Net.NetworkInformation.Ping pingSender = new System.Net.NetworkInformation.Ping();
                PingReply reply = await pingSender.SendPingAsync(ipAddress, 2000);

                string statusText = "";
                long roundtripTime = 0;

                if (reply.Status == IPStatus.Success)
                {
                    statusText = "Başarılı";
                    roundtripTime = reply.RoundtripTime;
                }
                else
                {
                    statusText = $"Başarısız ({reply.Status})";
                    roundtripTime = 0;
                }

                this.Invoke(new Action(() =>
                {
                    ListViewItem item = new ListViewItem(ipAddress);
                    item.SubItems.Add(statusText);
                    item.SubItems.Add($"{roundtripTime} ms");
                    item.SubItems.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                    if (reply.Status != IPStatus.Success)
                    {
                        item.ForeColor = System.Drawing.Color.Red;
                    }
                    else
                    {
                        item.ForeColor = System.Drawing.Color.DarkGreen;
                    }

                    listViewResults.Items.Add(item);
                    listViewResults.EnsureVisible(listViewResults.Items.Count - 1);
                }));
            }
            catch (Exception ex)
            {
                this.Invoke(new Action(() =>
                {
                    ListViewItem item = new ListViewItem(ipAddress);
                    item.SubItems.Add($"Hata: {ex.Message}");
                    item.SubItems.Add("0 ms");
                    item.SubItems.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    item.ForeColor = System.Drawing.Color.DarkRed;
                    listViewResults.Items.Add(item);
                }));
            }
        }
    }
}
