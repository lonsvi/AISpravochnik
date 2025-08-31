using HtmlAgilityPack;
using Microsoft.Web.WebView2.Core;
using System;
using System.Data.SQLite;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace AISpravochnik
{
    public partial class MainWindow : Window
    {
        private string dbPath = "spravochnik.db";
        private string wwwrootPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");

        public MainWindow()
        {
            InitializeComponent();
            InitializeWebView();
            InitializeDatabase();
        }

        private async void InitializeWebView()
        {
            try
            {
                await WebView.EnsureCoreWebView2Async(null);
                WebView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;

                // Формируем путь к index.html
                string indexPath = Path.Combine(wwwrootPath, "html", "index.html");
                if (!File.Exists(indexPath))
                {
                    MessageBox.Show($"Файл не найден: {indexPath}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // Преобразуем путь в URI для WebView2
                Uri uri = new Uri(indexPath);
                WebView.CoreWebView2.Navigate(uri.ToString());
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при инициализации WebView2: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void InitializeDatabase()
        {
            if (!File.Exists(dbPath))
            {
                SQLiteConnection.CreateFile(dbPath);
            }

            using (var connection = new SQLiteConnection($"Data Source={dbPath};Version=3;"))
            {
                connection.Open();
                string createTableQuery = @"CREATE TABLE IF NOT EXISTS KnowledgeBase (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Keyword TEXT NOT NULL,
                    Description TEXT NOT NULL
                )";
                using (var command = new SQLiteCommand(createTableQuery, connection))
                {
                    command.ExecuteNonQuery();
                }

                // Тестовые данные
                string insertQuery = @"INSERT OR IGNORE INTO KnowledgeBase (Keyword, Description) VALUES 
                    ('ИИ', 'Искусственный интеллект — область компьютерных наук, изучающая создание систем, способных выполнять задачи, требующие человеческого интеллекта.'),
                    ('C#', 'C# — современный объектно-ориентированный язык программирования, разработанный Microsoft для платформы .NET.')";
                using (var command = new SQLiteCommand(insertQuery, connection))
                {
                    command.ExecuteNonQuery();
                }
            }
        }

        private async void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            try
            {
                var message = JsonSerializer.Deserialize<Message>(args.WebMessageAsJson);
                if (message?.Action == "search")
                {
                    string query = message.Query?.Trim();
                    if (!string.IsNullOrEmpty(query))
                    {
                        string result = SearchInDatabase(query);
                        if (string.IsNullOrEmpty(result))
                        {
                            result = await SearchOnline(query);
                        }
                        // Отправляем результат в JavaScript
                        await WebView.CoreWebView2.ExecuteScriptAsync(
                            $"document.getElementById('result').innerText = '{result.Replace("'", "\\'").Replace("\n", "\\n")}';"
                        );
                    }
                    else
                    {
                        await WebView.CoreWebView2.ExecuteScriptAsync(
                            "document.getElementById('result').innerText = 'Ошибка: запрос пустой.';"
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                await WebView.CoreWebView2.ExecuteScriptAsync(
                    $"document.getElementById('result').innerText = 'Ошибка: {ex.Message.Replace("'", "\\'")}';"
                );
            }
        }

        private string SearchInDatabase(string query)
        {
            using (var connection = new SQLiteConnection($"Data Source={dbPath};Version=3;"))
            {
                connection.Open();
                string selectQuery = "SELECT Description FROM KnowledgeBase WHERE Keyword LIKE @keyword";
                using (var command = new SQLiteCommand(selectQuery, connection))
                {
                    command.Parameters.AddWithValue("@keyword", $"%{query}%");
                    var result = command.ExecuteScalar();
                    return result?.ToString();
                }
            }
        }

        private async Task<string> SearchOnline(string query)
        {
            try
            {
                using (var client = new HttpClient())
                {
                    string url = $"https://ru.wikipedia.org/wiki/{Uri.EscapeDataString(query.Replace(" ", "_"))}";
                    var response = await client.GetAsync(url);

                    if (!response.IsSuccessStatusCode)
                    {
                        return "Страница не найдена в Википедии. Попробуйте другой запрос.";
                    }

                    string html = await response.Content.ReadAsStringAsync();
                    var doc = new HtmlDocument();
                    doc.LoadHtml(html);

                    var paragraph = doc.DocumentNode.SelectSingleNode("//div[@id='mw-content-text']//p[not(@class='mw-empty-elt')][1]");
                    if (paragraph != null)
                    {
                        return paragraph.InnerText.Trim();
                    }
                    else
                    {
                        return "Информация не найдена на странице.";
                    }
                }
            }
            catch
            {
                return "Ошибка при поиске в интернете. Проверьте подключение или попробуйте позже.";
            }
        }
    }

    public class Message
    {
        public string Action { get; set; }
        public string Query { get; set; }
    }
}