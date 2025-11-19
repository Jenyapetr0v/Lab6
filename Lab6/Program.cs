using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

// --- Перелічення (Enums) ---

public enum Priority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3
}

public enum TicketStatus
{
    New,
    Assigned,
    Completed
}

// --- Клас Заявки (Дані) ---

public class SupportRequest
{
    public int Id { get; }
    public string ClientName { get; }
    public string Description { get; }
    public Priority Priority { get; }
    public TicketStatus Status { get; set; }
    public string? AssignedEmployeeName { get; set; }

    public SupportRequest(int id, string clientName, string description, Priority priority)
    {
        Id = id;
        ClientName = clientName;
        Description = description;
        Priority = priority;
        Status = TicketStatus.New;
        AssignedEmployeeName = null;
    }

    public override string ToString()
    {
        string employee = AssignedEmployeeName ?? "Не призначено";
        return $"[ID: {Id}, Клієнт: {ClientName}, Пріоритет: {Priority}, Статус: {Status}, Виконавець: {employee}]\n   Опис: {Description}";
    }
}

// --- Клас Клієнта ---

public class Client
{
    public string Name { get; }

    public Client(string name)
    {
        Name = name;
    }

    public void SubmitTicket(SupportSystem system, string description, Priority priority)
    {
        Console.WriteLine($"\n--- Клієнт {Name} подає заявку: '{description}' (Пріоритет: {priority}) ---");
        system.SubmitTicket(this.Name, description, priority);
    }

    public void OnClientNotification(string clientName, string message)
    {
        if (clientName == this.Name)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"[Сповіщення для {Name}]: {message}");
            Console.ResetColor();
        }
    }
}

// --- Клас Співробітника ---

public class SupportEmployee
{
    public string Name { get; }
    public bool IsBusy { get; private set; }
    public SupportRequest? CurrentTicket { get; private set; }

    public SupportEmployee(string name)
    {
        Name = name;
        IsBusy = false;
        Console.WriteLine($"[Створено співробітника: {Name}]");
    }

    public void OnEmployeeNotification(string employeeName, SupportRequest ticket)
    {
        if (employeeName == this.Name)
        {
            IsBusy = true;
            CurrentTicket = ticket;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"[Сповіщення для {Name}]: Вам призначено нову заявку ID {ticket.Id} від {ticket.ClientName}.");
            Console.ResetColor();
            Console.WriteLine($"...{Name} починає роботу над заявкою ID {ticket.Id}...");
        }
    }

    public void CompleteCurrentTicket(SupportSystem system)
    {
        if (IsBusy && CurrentTicket != null)
        {
            Console.WriteLine($"\n--- {Name} завершує роботу над заявкою ID {CurrentTicket.Id} ---");
            system.CompleteTicket(this.Name);
        }
        else
        {
            Console.WriteLine($"{Name} не має активних заявок.");
        }
    }

    public void MarkAsFree()
    {
        this.IsBusy = false;
        this.CurrentTicket = null;
        Console.WriteLine($"[System] {Name} тепер вільний.");
    }
}

// --- Головний Клас Системи (Керування Подіями) ---

public class SupportSystem
{
    public delegate void ClientNotificationHandler(string clientName, string message);
    public delegate void EmployeeNotificationHandler(string employeeName, SupportRequest ticket);

    public event ClientNotificationHandler? NotifyClient;
    public event EmployeeNotificationHandler? NotifyEmployee;

    private List<SupportRequest> _pendingTickets = new List<SupportRequest>();
    private List<SupportRequest> _completedTickets = new List<SupportRequest>();
    private List<Client> _clients = new List<Client>();
    private List<SupportEmployee> _staff = new List<SupportEmployee>();

    private int _nextTicketId = 1;

    public bool HasPendingTickets() => _pendingTickets.Any();
    public IEnumerable<SupportRequest> GetPendingTickets() => _pendingTickets;
    public IEnumerable<SupportEmployee> GetStaff() => _staff;

    public void RegisterClient(Client client)
    {
        _clients.Add(client);
        this.NotifyClient += client.OnClientNotification;
    }

    public Client GetOrCreateClient(string name)
    {
        var client = _clients.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (client == null)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"[System] Реєстрація нового клієнта: {name}");
            Console.ResetColor();

            client = new Client(name);
            this.RegisterClient(client);
        }
        return client;
    }

    public void RegisterEmployee(SupportEmployee employee)
    {
        _staff.Add(employee);
        this.NotifyEmployee += employee.OnEmployeeNotification;
    }

    public void SubmitTicket(string clientName, string description, Priority priority)
    {
        var ticket = new SupportRequest(_nextTicketId++, clientName, description, priority);
        _pendingTickets.Add(ticket); // Додаємо заявку до загального списку

        NotifyClient?.Invoke(clientName, $"Ваша заявка '{description}' (ID: {ticket.Id}) прийнята.");

        // Запускаємо логіку призначення (яка тепер включає переривання)
        TryToAssignTickets();
    }

    private void AssignTicketToEmployee(SupportRequest ticket, SupportEmployee employee)
    {
        ticket.Status = TicketStatus.Assigned;
        ticket.AssignedEmployeeName = employee.Name;

        // Сповіщаємо клієнта про призначення
        NotifyClient?.Invoke(ticket.ClientName, $"Ваша заявка ID {ticket.Id} взята в обробку співробітником {employee.Name}.");

        // Сповіщаємо конкретного співробітника про нове завдання (він стане IsBusy)
        NotifyEmployee?.Invoke(employee.Name, ticket);
    }

    private void TryToAssignTickets()
    {
        Console.WriteLine("[System] Спроба призначення заявок...");

        // 1. Знаходимо найпріоритетнішу заявку, яка ще не призначена
        var newTicket = _pendingTickets
            .Where(t => t.Status == TicketStatus.New)
            .OrderByDescending(t => t.Priority)
            .ThenBy(t => t.Id)
            .FirstOrDefault();

        if (newTicket == null)
        {
            Console.WriteLine("[System] Немає нових заявок у черзі.");
            return; // Немає нових заявок для призначення
        }

        // 2.  знайти вільного співробітника
        var freeEmployee = _staff.FirstOrDefault(e => !e.IsBusy);
        if (freeEmployee != null)
        {
            Console.WriteLine($"[System] Призначаємо заявку ID {newTicket.Id} вільному співробітнику {freeEmployee.Name}.");
            AssignTicketToEmployee(newTicket, freeEmployee); // Використовуємо допоміжний метод
            return; // Заявку призначено
        }

        Console.WriteLine($"[System] Всі співробітники зайняті. Перевірка пріоритету нової заявки ID {newTicket.Id} (Пріоритет: {newTicket.Priority}).");

        // Шукаємо співробітника, що працює над заявкою з пріоритетом
        // МЕНШИМ, ніж у нашої нової заявки.
        // Якщо таких декілька, обираємо того, хто працює над найменш пріоритетною.
        var employeeToInterrupt = _staff
            .Where(e => e.IsBusy && e.CurrentTicket != null && e.CurrentTicket.Priority < newTicket.Priority)
            .OrderBy(e => e.CurrentTicket!.Priority) // Знаходимо того, хто працює над найнижчим пріоритетом
            .FirstOrDefault();

        if (employeeToInterrupt != null)
        {
            
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine($"[System] КРИТИЧНЕ ПЕРЕРИВАННЯ!");
            Console.WriteLine($"  Нова заявка ID {newTicket.Id} ({newTicket.Priority}) має вищий пріоритет.");
            Console.WriteLine($"  Співробітник {employeeToInterrupt.Name} перериває роботу над заявкою ID {employeeToInterrupt.CurrentTicket!.Id} ({employeeToInterrupt.CurrentTicket.Priority}).");
            Console.ResetColor();

            // 1. Отримуємо заявку, яку перервали
            var interruptedTicket = employeeToInterrupt.CurrentTicket;

            // 2. "Звільняємо" співробітника (очищуємо його IsBusy та CurrentTicket)
            employeeToInterrupt.MarkAsFree();

            // 3. Повертаємо перервану заявку назад у чергу
            if (interruptedTicket != null)
            {
                interruptedTicket.Status = TicketStatus.New; // Статус знову "Нова"
                interruptedTicket.AssignedEmployeeName = null;
                Console.WriteLine($"[System] Заявка ID {interruptedTicket.Id} повернена до черги зі статусом 'New'.");
            }

            // 4. Призначаємо нову високопріоритетну заявку цьому співробітнику
            AssignTicketToEmployee(newTicket, employeeToInterrupt);
        }
        else
        {
            // 5. Переривання неможливе
            Console.WriteLine($"[System] Неможливо призначити заявку ID {newTicket.Id}. Всі співробітники зайняті завданнями з таким же або вищим пріоритетом.");
            // Заявка залишається в черзі зі статусом 'New'
        }
    }


    public void CompleteTicket(string employeeName)
    {
        var employee = _staff.FirstOrDefault(e => e.Name == employeeName);
        if (employee == null || !employee.IsBusy || employee.CurrentTicket == null)
        {
            Console.WriteLine($"[System] Помилка: Співробітник {employeeName} не знайдений або не має активної заявки.");
            return;
        }

        var ticket = employee.CurrentTicket;

        // Оновлюємо стан
        ticket.Status = TicketStatus.Completed;
        _pendingTickets.Remove(ticket); // Видаляємо з активних
        _completedTickets.Add(ticket); // Додаємо до завершених

        Console.WriteLine($"[System] Заявка ID {ticket.Id} виконана.");

        NotifyClient?.Invoke(ticket.ClientName, $"Ваша заявка ID {ticket.Id} ('{ticket.Description}') ВИКОНАНА.");

        // Звільняємо співробітника
        employee.MarkAsFree();

        // --- 4. Відписка від Подій ---
        bool clientHasOtherTickets = _pendingTickets.Any(t => t.ClientName == ticket.ClientName);

        if (!clientHasOtherTickets)
        {
            var client = _clients.FirstOrDefault(c => c.Name == ticket.ClientName);
            if (client != null)
            {
                this.NotifyClient -= client.OnClientNotification;
                Console.ForegroundColor = ConsoleColor.Gray;
                Console.WriteLine($"[System] Клієнт {client.Name} не має інших активних заявок і відписаний від сповіщень.");
                Console.ResetColor();
            }
        }
        TryToAssignTickets();
    }
}

// --- Клас Запуску Симуляції ---

public class Program
{
    // ... (Метод Main та решта класу Program залишаються БЕЗ ЗМІН) ...
    public static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("--- Симуляція роботи Технічної Підтримки IT-компанії ---");

        var system = new SupportSystem();

        // Створюємо "шаблонних" клієнтів для демо-заявок
        var clientDmytro = new Client("Дмитро");
        var clientOlga = new Client("Ольга");

        var empIvan = new SupportEmployee("Іван (Технік)");
        var empAnna = new SupportEmployee("Анна (Аналітик)");

        // Реєструємо їх
        system.RegisterClient(clientDmytro);
        system.RegisterClient(clientOlga);
        system.RegisterEmployee(empIvan);
        system.RegisterEmployee(empAnna);

        Console.WriteLine("\n--- Система готова до роботи. Очікування заявок... ---");

        bool simulationRunning = true;
        while (simulationRunning)
        {
            Console.WriteLine("\n==============================================");
            Console.WriteLine("Оберіть дію:");
            Console.WriteLine("1. Подати нову заявку");
            Console.WriteLine("2. Завершити обробку заявки (симуляція роботи)");
            Console.WriteLine("3. Показати чергу заявок");
            Console.WriteLine("4. Показати повний стан системи");
            Console.WriteLine("5. Додати демонстраційні заявки");
            Console.WriteLine("6. Завершити симуляцію");
            Console.Write("Ваш вибір: ");

            string? choice = Console.ReadLine();
            Console.WriteLine("==============================================");

            switch (choice)
            {
                case "1":
                    HandleNewTicket(system);
                    break;
                case "2":
                    HandleCompleteTicket(system);
                    break;
                case "3":
                    ShowQueue(system);
                    break;
                case "4":
                    ShowSystemStatus(system);
                    break;
                case "5":
                    AddDemoTickets(system, clientDmytro, clientOlga);
                    break;
                case "6":
                    simulationRunning = false;
                    Console.WriteLine("Завершення симуляції...");
                    break;
                default:
                    Console.WriteLine("Невірний вибір. Спробуйте ще раз.");
                    break;
            }
        }
    }

    /// <summary>
    /// Допоміжний метод для меню (подання нової заявки)
    /// </summary>
    private static void HandleNewTicket(SupportSystem system)
    {
        Console.Write("Введіть ім'я клієнта: ");
        string clientName = Console.ReadLine() ?? "Анонім";
        if (string.IsNullOrWhiteSpace(clientName))
        {
            clientName = "Анонім";
        }

        Client client = system.GetOrCreateClient(clientName);

        Console.Write("Опишіть проблему: ");
        string desc = Console.ReadLine() ?? "Без опису";

        // Цикл валідації для пріоритету
        Priority prio;
        while (true)
        {
            Console.WriteLine("Оберіть пріоритет:");
            Console.WriteLine("  1. Low (Низький)");
            Console.WriteLine("  2. Normal (Нормальний)");
            Console.WriteLine("  3. High (Високий)");
            Console.WriteLine("  4. Critical (Критичний)");
            Console.Write("Ваш вибір (1-4): ");

            if (int.TryParse(Console.ReadLine(), out int choice))
            {
                switch (choice)
                {
                    case 1:
                        prio = Priority.Low;
                        break;
                    case 2:
                        prio = Priority.Normal;
                        break;
                    case 3:
                        prio = Priority.High;
                        break;
                    case 4:
                        prio = Priority.Critical;
                        break;
                    default:
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("Помилка: Необхідно ввести число від 1 до 4.");
                        Console.ResetColor();
                        continue;
                }

                break;
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Помилка: Необхідно ввести число.");
                Console.ResetColor();
            }
        }

        client.SubmitTicket(system, desc, prio);
    }

    /// <summary>
    /// Допоміжний метод для меню (завершення заявки)
    /// </summary>
    private static void HandleCompleteTicket(SupportSystem system)
    {
        var busyStaff = system.GetStaff().Where(e => e.IsBusy).ToList();
        if (!busyStaff.Any())
        {
            Console.WriteLine("Немає співробітників, що наразі працюють над заявками.");
            return;
        }

        Console.WriteLine("Хто завершує заявку?");
        for (int i = 0; i < busyStaff.Count; i++)
        {
            Console.WriteLine($"{i + 1}. {busyStaff[i].Name} (Працює над ID: {busyStaff[i].CurrentTicket?.Id}, Пріоритет: {busyStaff[i].CurrentTicket?.Priority})");
        }
        Console.Write("Вибір: ");

        if (int.TryParse(Console.ReadLine(), out int empIndex) && empIndex >= 1 && empIndex <= busyStaff.Count)
        {
            ((SupportEmployee)busyStaff[empIndex - 1]).CompleteCurrentTicket(system);
        }
        else
        {
            Console.WriteLine("Невірний вибір співробітника.");
        }
    }

    /// <summary>
    /// Допоміжний метод для меню (показ черги)
    /// </summary>
    private static void ShowQueue(SupportSystem system)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("--- Поточна Черга Заявок (відсортовано) ---");
        var pending = system.GetPendingTickets().ToList();

        if (!pending.Any())
        {
            Console.WriteLine("Черга порожня.");
        }
        else
        {
            // Сортування від Critical(3) до Low(0) завдяки OrderByDescending
            foreach (var ticket in pending.OrderByDescending(t => t.Priority).ThenBy(t => t.Id))
            {
                Console.WriteLine($"  {ticket}");
            }
        }
        Console.ResetColor();
    }

    /// <summary>
    /// Допоміжний метод для меню (повний стан системи)
    /// </summary>
    private static void ShowSystemStatus(SupportSystem system)
    {
        Console.WriteLine("--- Повний Стан Системи ---");

        ShowQueue(system); // Викликаємо метод показу черги

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("\n[Стан Співробітників]:");
        foreach (var emp in system.GetStaff())
        {
            string status = emp.IsBusy ? $"Зайнятий (Заявка ID {emp.CurrentTicket?.Id}, Пріоритет: {emp.CurrentTicket?.Priority})" : "Вільний";
            Console.WriteLine($"  - {emp.Name}: {status}");
        }
        Console.ResetColor();
    }

    /// <summary>
    /// Додає демонстраційні заявки до системи.
    /// </summary>
    private static void AddDemoTickets(SupportSystem system, Client dmytro, Client olga)
    {
        Console.WriteLine("\n--- Додавання демонстраційних заявок ---");

        // Змінив пріоритети для кращої демонстрації переривання

        // Дмитро подає High заявку.
        dmytro.SubmitTicket(system, "Проблема з доступом до серверів", Priority.High);
        Thread.Sleep(200);

        // Ольга подає Normal заявку.
        olga.SubmitTicket(system, "Помилка в програмному забезпеченні", Priority.Normal);
        Thread.Sleep(200);

        // Додамо ще одну, низького пріоритету
        dmytro.SubmitTicket(system, "Оновити антивірус (не терміново)", Priority.Low);
        Thread.Sleep(200);

        Console.WriteLine("\n--- Демо-заявки додано. Спробуйте додати Critical, щоб побачити переривання. ---");
    }
}