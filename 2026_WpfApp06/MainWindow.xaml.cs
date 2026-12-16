
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

using LiveCharts;
using LiveCharts.Wpf;

namespace _2026_WpfApp06
{
    public partial class MainWindow : Window
    {
        // HTTP連線
        private static readonly HttpClient client = new HttpClient()
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        // 儲存AQI資料
        private List<AqiRecord> aqiList = new List<AqiRecord>();

        public MainWindow()
        {
            InitializeComponent();

            // API網址，請填入自己重新申請的API Key
            UrlTextBox.Text =
                "https://data.moenv.gov.tw/api/v2/aqx_p_432?format=json&offset=0&limit=1000&api_key=4aa0d484-bebc-4129-aaff-1c2e336c2f67";
        }

        // 按下取得AQI按鈕
        private async void GetAqiButton_Click(
            object sender, RoutedEventArgs e)
        {
            try
            {
                GetAqiButton.IsEnabled = false;

                StatusTextBlock.Text = "正在下載AQI資料...";

                string url = UrlTextBox.Text.Trim();

                if (string.IsNullOrWhiteSpace(url) ||
                    url.Contains("請填入自己的API_KEY"))
                {
                    throw new Exception("請輸入正確的API網址及API Key！");
                }

                // 連接API並取得JSON
                HttpResponseMessage response =
                    await client.GetAsync(url);

                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();

                // 解析JSON
                using JsonDocument document =
                    JsonDocument.Parse(json);

                JsonElement root = document.RootElement;

                // 自動尋找測站資料陣列
                JsonElement records = FindRecordsArray(root);

                aqiList.Clear();

                // 逐筆讀取測站資料
                foreach (JsonElement item in records.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                        continue;

                    AqiRecord data = new AqiRecord();

                    data.SiteName = GetValue(item, "sitename");
                    data.County = GetValue(item, "county");
                    data.AQI = GetValue(item, "aqi");
                    data.Status = GetValue(item, "status");
                    data.PM25 = GetValue(item, "pm2.5");
                    data.PM10 = GetValue(item, "pm10");
                    data.O3 = GetValue(item, "o3");
                    data.PublishTime = GetValue(item, "publishtime");

                    aqiList.Add(data);
                }

                if (aqiList.Count == 0)
                {
                    throw new Exception(
                        "沒有找到測站資料，請確認API回傳內容及API Key。");
                }

                // 更新DataGrid
                AqiDataGrid.ItemsSource = null;
                AqiDataGrid.ItemsSource = aqiList;

                // 更新AQI資訊卡
                ShowAqiCards();

                // 更新圖表
                ShowAqiChart();

                // 更新狀態
                StatusTextBlock.Text =
                    "資料取得成功！共取得 " +
                    aqiList.Count + " 個測站資料";

                MessageBox.Show(
                    "AQI資料取得成功！\n共取得 " +
                    aqiList.Count + " 筆資料。",
                    "完成",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = "資料取得失敗";

                MessageBox.Show(
                    "取得AQI資料時發生錯誤：\n" +
                    ex.Message,
                    "錯誤",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                GetAqiButton.IsEnabled = true;
            }
        }

        // 自動尋找JSON中的測站資料陣列
        private JsonElement FindRecordsArray(JsonElement root)
        {
            // 情況一：最外層就是陣列
            if (root.ValueKind == JsonValueKind.Array)
            {
                if (IsSiteArray(root))
                    return root;

                foreach (JsonElement item in root.EnumerateArray())
                {
                    try
                    {
                        return FindRecordsArray(item);
                    }
                    catch (Exception)
                    {
                        // 繼續尋找下一個項目
                    }
                }
            }

            // 情況二：最外層是物件
            if (root.ValueKind == JsonValueKind.Object)
            {
                // 優先尋找records欄位
                if (root.TryGetProperty(
                    "records", out JsonElement records))
                {
                    if (records.ValueKind == JsonValueKind.Array &&
                        IsSiteArray(records))
                    {
                        return records;
                    }

                    return FindRecordsArray(records);
                }

                // 遞迴搜尋其他巢狀欄位
                foreach (JsonProperty property in root.EnumerateObject())
                {
                    try
                    {
                        return FindRecordsArray(property.Value);
                    }
                    catch (Exception)
                    {
                        // 繼續尋找下一個欄位
                    }
                }
            }

            throw new Exception(
                "找不到測站資料陣列，請檢查API回傳的JSON格式。");
        }

        // 判斷是否為測站資料陣列
        private bool IsSiteArray(JsonElement array)
        {
            if (array.ValueKind != JsonValueKind.Array ||
                array.GetArrayLength() == 0)
                return false;

            JsonElement first = array[0];

            if (first.ValueKind != JsonValueKind.Object)
                return false;

            return first.TryGetProperty("sitename", out _) ||
                   first.TryGetProperty("aqi", out _);
        }

        // 讀取JSON欄位
        private string GetValue(JsonElement item, string name)
        {
            if (item.TryGetProperty(
                name, out JsonElement value))
            {
                if (value.ValueKind == JsonValueKind.Null)
                    return "";

                return value.ToString();
            }

            return "";
        }

        // 將AQI轉換成數字
        private bool TryGetAqi(string value, out double result)
        {
            return double.TryParse(
                value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out result);
        }

        // 依照AQI數值設定顏色
        private Brush GetAqiColor(double aqi)
        {
            if (aqi <= 50)
                return Brushes.LightGreen;
            else if (aqi <= 100)
                return Brushes.Yellow;
            else if (aqi <= 150)
                return Brushes.Orange;
            else if (aqi <= 200)
                return Brushes.Tomato;
            else if (aqi <= 300)
                return Brushes.Purple;
            else
                return Brushes.Maroon;
        }

        // 顯示AQI資訊卡
        private void ShowAqiCards()
        {
            AqiWrapPanel.Children.Clear();

            foreach (AqiRecord data in aqiList)
            {
                double aqi;

                if (!TryGetAqi(data.AQI, out aqi))
                    continue;

                Border card = new Border();

                card.Width = 155;
                card.Height = 90;
                card.Margin = new Thickness(5);
                card.Padding = new Thickness(8);
                card.CornerRadius = new CornerRadius(8);
                card.Background = GetAqiColor(aqi);

                StackPanel panel = new StackPanel();

                TextBlock site = new TextBlock();

                site.Text = data.SiteName;
                site.FontSize = 16;
                site.FontWeight = FontWeights.Bold;
                site.TextAlignment = TextAlignment.Center;

                TextBlock value = new TextBlock();

                value.Text = "AQI：" + data.AQI;
                value.FontSize = 20;
                value.FontWeight = FontWeights.Bold;
                value.TextAlignment = TextAlignment.Center;

                TextBlock status = new TextBlock();

                status.Text = data.Status;
                status.FontSize = 14;
                status.TextAlignment = TextAlignment.Center;

                panel.Children.Add(site);
                panel.Children.Add(value);
                panel.Children.Add(status);

                card.Child = panel;

                AqiWrapPanel.Children.Add(card);
            }
        }

        // 顯示AQI長條圖
        private void ShowAqiChart()
        {
            // 只取前15筆有效AQI資料
            var chartData = aqiList
                .Where(x => TryGetAqi(x.AQI, out _))
                .Take(15)
                .ToList();

            // 清除原本圖表
            AqiChart.Series.Clear();
            AqiChart.AxisX.Clear();
            AqiChart.AxisY.Clear();

            // 設定長條圖數值
            AqiChart.Series.Add(
                new ColumnSeries
                {
                    Title = "AQI",

                    Values = new ChartValues<double>(
                        chartData.Select(x =>
                        {
                            double value;
                            TryGetAqi(x.AQI, out value);
                            return value;
                        })
                    ),

                    DataLabels = true
                }
            );

            // X軸：測站名稱
            AqiChart.AxisX.Add(
                new Axis
                {
                    Title = "測站名稱",

                    Labels = chartData
                        .Select(x => x.SiteName)
                        .ToList(),

                    LabelsRotation = 45
                }
            );

            // Y軸：AQI數值
            AqiChart.AxisY.Add(
                new Axis
                {
                    Title = "AQI數值",
                    MinValue = 0
                }
            );
        }
    }

    // AQI資料類別
    public class AqiRecord
    {
        public string SiteName { get; set; } = "";

        public string County { get; set; } = "";

        public string AQI { get; set; } = "";

        public string Status { get; set; } = "";

        public string PM25 { get; set; } = "";

        public string PM10 { get; set; } = "";

        public string O3 { get; set; } = "";

        public string PublishTime { get; set; } = "";
    }
}
