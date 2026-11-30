namespace Deed.Application.BankNotifications.Import;

internal static class BankCategoryRules
{
    private static readonly string[] CarAliases = ["car", "auto", "vehicle", "авто", "машин"];

    internal static readonly IReadOnlyList<MccRange> MccRanges =
    [
        new(5300, 5300, BankCategoryConcept.Groceries),
        new(5411, 5411, BankCategoryConcept.Groceries),
        new(5422, 5422, BankCategoryConcept.Groceries),
        new(5441, 5441, BankCategoryConcept.Groceries),
        new(5451, 5451, BankCategoryConcept.Groceries),
        new(5462, 5462, BankCategoryConcept.Groceries),
        new(5499, 5499, BankCategoryConcept.Groceries),
        new(5811, 5814, BankCategoryConcept.Restaurants),
        new(4111, 4111, BankCategoryConcept.Transport),
        new(4121, 4121, BankCategoryConcept.Transport),
        new(4131, 4131, BankCategoryConcept.Transport),
        new(4789, 4789, BankCategoryConcept.Transport),
        new(5541, 5542, BankCategoryConcept.Fuel),
        new(5983, 5983, BankCategoryConcept.Fuel),
        new(4784, 4784, BankCategoryConcept.Car),
        new(5511, 5511, BankCategoryConcept.Car),
        new(5521, 5521, BankCategoryConcept.Car),
        new(5531, 5533, BankCategoryConcept.Car),
        new(5599, 5599, BankCategoryConcept.Car),
        new(7512, 7512, BankCategoryConcept.Car),
        new(7523, 7523, BankCategoryConcept.Car),
        new(7531, 7549, BankCategoryConcept.Car),
        new(4814, 4814, BankCategoryConcept.Utilities),
        new(4816, 4816, BankCategoryConcept.Utilities),
        new(4899, 4899, BankCategoryConcept.Utilities),
        new(4900, 4900, BankCategoryConcept.Utilities),
        new(1500, 1799, BankCategoryConcept.Housing),
        new(5200, 5261, BankCategoryConcept.Housing),
        new(5712, 5722, BankCategoryConcept.Housing),
        new(6513, 6513, BankCategoryConcept.Housing),
        new(4119, 4119, BankCategoryConcept.Healthcare),
        new(5047, 5047, BankCategoryConcept.Healthcare),
        new(5122, 5122, BankCategoryConcept.Healthcare),
        new(5912, 5912, BankCategoryConcept.Healthcare),
        new(5975, 5976, BankCategoryConcept.Healthcare),
        new(8011, 8099, BankCategoryConcept.Healthcare),
        new(5977, 5977, BankCategoryConcept.Beauty),
        new(7230, 7231, BankCategoryConcept.Beauty),
        new(7297, 7298, BankCategoryConcept.Beauty),
        new(5735, 5735, BankCategoryConcept.Entertainment),
        new(5815, 5818, BankCategoryConcept.Entertainment),
        new(5945, 5945, BankCategoryConcept.Entertainment),
        new(7829, 7829, BankCategoryConcept.Entertainment),
        new(7832, 7832, BankCategoryConcept.Entertainment),
        new(7841, 7841, BankCategoryConcept.Entertainment),
        new(7911, 7911, BankCategoryConcept.Entertainment),
        new(7922, 7922, BankCategoryConcept.Entertainment),
        new(7929, 7929, BankCategoryConcept.Entertainment),
        new(7932, 7933, BankCategoryConcept.Entertainment),
        new(7941, 7941, BankCategoryConcept.Entertainment),
        new(7991, 7999, BankCategoryConcept.Entertainment),
        new(5111, 5111, BankCategoryConcept.Education),
        new(5942, 5943, BankCategoryConcept.Education),
        new(8211, 8299, BankCategoryConcept.Education),
        new(8351, 8351, BankCategoryConcept.Education),
        new(5611, 5699, BankCategoryConcept.Clothing),
        new(3000, 3999, BankCategoryConcept.Travel),
        new(4112, 4112, BankCategoryConcept.Travel),
        new(4411, 4411, BankCategoryConcept.Travel),
        new(4511, 4511, BankCategoryConcept.Travel),
        new(4582, 4582, BankCategoryConcept.Travel),
        new(4722, 4723, BankCategoryConcept.Travel),
        new(7011, 7012, BankCategoryConcept.Travel),
        new(7032, 7033, BankCategoryConcept.Travel),
        new(5193, 5193, BankCategoryConcept.Gifts),
        new(5944, 5944, BankCategoryConcept.Gifts),
        new(5947, 5947, BankCategoryConcept.Gifts),
        new(5992, 5992, BankCategoryConcept.Gifts),
        new(8398, 8398, BankCategoryConcept.Donate),
        new(8651, 8651, BankCategoryConcept.Donate),
        new(8661, 8661, BankCategoryConcept.Donate)
    ];

    internal static readonly IReadOnlyList<KeywordRule> OutgoingKeywords =
    [
        KeywordRule.Create(BankCategoryConcept.Donate, "donate", "donation", "благодійн*", "пожертв*", "charity", "united24", "prytula", "притула", "повернись живим", "come back alive", "волонтер*", "зсу"),
        KeywordRule.Create(BankCategoryConcept.Fuel, "азс", "wog", "okko", "окко", "shell", "socar", "upg", "brsm", "amic", "klo", "glusco", "укрнафта", "ukrnafta", "паливо", "пальне", "fuel", "petrol", "gas station"),
        KeywordRule.Create(BankCategoryConcept.Healthcare, "аптек*", "pharmac*", "apteka", "подорожник", "анц", "ліки", "клінік*", "clinic*", "лікарн*", "hospital", "стоматолог*", "dental", "dentist", "лікар*", "medical", "медичн*", "медіс", "helsi", "добробут", "dobrobut", "synevo", "сінево", "ilaboratory", "оптика", "optic*"),
        KeywordRule.Create(BankCategoryConcept.Groceries, "silpo", "сільпо", "atb", "атб", "novus", "новус", "fora", "фора", "auchan", "ашан", "varus", "варус", "furshet", "фуршет", "eko market", "еко маркет", "megamarket", "мегамаркет", "tavria", "таврія", "brusnichka", "брусничка", "spar", "спар", "velmart", "велмарт", "kopiyka", "копійка", "рукавичка", "rukavychka", "продукти", "продуктов*", "grocer*", "supermarket*", "супермаркет*", "bakery", "пекарня", "хлібозавод"),
        KeywordRule.Create(BankCategoryConcept.Restaurants, "kfc", "mcdonald*", "макдональдз", "burger king", "бургер кінг", "pizza*", "піц*", "sushi", "суші", "coffee", "кава", "кав ярня", "cafe", "кафе", "ресторан*", "restaurant*", "starbucks", "aroma kava", "арома кава", "lviv croissants", "львівські круасани", "glovo", "bolt food", "uber eats", "wolt", "dominos", "puzata hata", "пузата хата", "pub", "паб", "bar", "бар", "canteen", "їдальня", "bistro", "шаурма", "shaurma", "kebab", "кебаб", "burger*", "бургер*"),
        KeywordRule.Create(BankCategoryConcept.Travel, "booking com", "booking", "airbnb", "ryanair", "wizz*", "ukraine international", "міжнародні авіалінії україни", "aviasales", "skyscanner", "hotel*", "готел*", "hostel*", "хостел*", "укрзалізниц*", "ukrzaliznyc*", "ukrzaliznyt*", "flixbus", "поїзд*", "авіа*"),
        KeywordRule.Create(BankCategoryConcept.Transport, "uber", "bolt", "uklon", "уклон", "убер", "болт", "taxi", "таксі", "metro", "метро", "метрополітен*", "kyiv digital", "kyivpastrans", "київпастранс", "маршрутк*", "проїзд*", "транспорт*", "трамвай*", "електробус*", "е квиток"),
        KeywordRule.Create(BankCategoryConcept.Utilities, "комунал*", "коммунал*", "utilities", "kyivstar", "київстар", "vodafone", "водафон", "lifecell", "лайфселл", "ukrtelecom", "укртелеком", "datagroup", "датагруп", "volia", "воля", "triolan", "тріолан", "інтернет", "internet", "dtek", "дтек", "обленерго", "oblenergo", "водоканал*", "київводоканал", "теплоенерго", "київтеплоенерго", "газопостачан*", "за газ", "за світло", "за воду", "за електроенергію", "за опалення", "електроенергі*", "опалення", "водопостачан*", "electricity", "heating"),
        KeywordRule.Create(BankCategoryConcept.Housing, "оренд*", "rent", "квартплата", "іпотек*", "mortgage", "осбб", "осмд", "ремонт*", "будівельн*", "епіцентр", "epicentr", "leroy merlin", "леруа", "jysk", "ikea", "ікеа", "меблі", "furniture"),
        KeywordRule.Create(BankCategoryConcept.Entertainment, "netflix", "spotify", "youtube", "steam", "playstation", "xbox", "nintendo", "apple com bill", "itunes", "google play", "googleplay", "megogo", "apple music", "hbo", "disney", "cinema*", "кінотеатр*", "кіно", "multiplex", "мультиплекс", "planeta kino", "планета кіно", "concert*", "концерт*", "театр*", "theatre", "karabas", "караб*", "ticketsua", "bowling", "боулінг", "нічний клуб", "nightclub", "quest", "квест", "museum", "музей", "zoo", "зоопарк", "аквапарк", "aquapark", "epic games", "twitch"),
        KeywordRule.Create(BankCategoryConcept.Education, "udemy", "coursera", "prometheus", "прометеус", "duolingo", "lingoda", "skillshare", "школа", "school", "університет*", "university", "інститут*", "академі*", "academy", "курси", "courses", "навчання", "tutor", "репетитор*", "книгарня", "yakaboo", "підручник*"),
        KeywordRule.Create(BankCategoryConcept.Clothing, "zara", "h m", "lc waikiki", "waikiki", "reserved", "sinsay", "cropp", "bershka", "pull bear", "mango", "new yorker", "deichmann", "intertop", "інтертоп", "nike", "adidas", "puma", "одяг", "взуття", "clothes", "footwear", "answear", "kasta", "каста", "love republic", "befree", "colin s", "terranova"),
        KeywordRule.Create(BankCategoryConcept.Gifts, "подарун*", "gift*", "квіти", "квіткар*", "flowers", "florist*", "bouquet", "букет*", "ювелір*", "jewel*"),
        KeywordRule.Create(BankCategoryConcept.Beauty, "салон краси", "barbershop", "барбер*", "beauty", "манікюр*", "перукар*", "косметик*", "eva", "ева", "watsons"),
        KeywordRule.Create(BankCategoryConcept.Car, "parking", "паркінг*", "парковк*", "автомийк*", "car wash", "автосервіс*", "шиномонтаж*", "запчастин*", "осцпв", "автоцивілк*")
    ];

    internal static readonly IReadOnlyList<KeywordRule> IncomingKeywords =
    [
        KeywordRule.Create(BankCategoryConcept.Salary, "salary", "зарплат*", "заробітн*", "аванс", "payroll", "wage*", "оплата праці", "зп"),
        KeywordRule.Create(BankCategoryConcept.Cashback, "cashback", "cash back", "кешбек*", "кешбэк*", "кеш бек"),
        KeywordRule.Create(BankCategoryConcept.Gifts, "подарун*", "gift*", "дарунок", "з днем народження", "день народження", "birthday"),
        KeywordRule.Create(BankCategoryConcept.Sales, "olx", "prom ua", "продаж товар*", "sale of", "оплата за товар*")
    ];

    internal static readonly IReadOnlyDictionary<BankCategoryConcept, string[][]> Names = new Dictionary<BankCategoryConcept, string[][]>
    {
        [BankCategoryConcept.Groceries] = [["grocer", "food", "supermarket", "продукт", "їжа", "харчуван", "супермаркет"]],
        [BankCategoryConcept.Restaurants] = [["restaurant", "cafe", "dining", "eating", "ресторан", "кафе", "харчуван"], ["entertainment", "розваг", "leisure", "дозвілля"]],
        [BankCategoryConcept.Transport] = [["transport", "taxi", "commute", "транспорт", "таксі", "проїзд"], CarAliases],
        [BankCategoryConcept.Fuel] = [["fuel", "petrol", "паливо", "пальне", "бензин"], CarAliases],
        [BankCategoryConcept.Car] = [CarAliases],
        [BankCategoryConcept.Utilities] = [["utilit", "комунал", "communal", "bills", "internet", "інтернет", "mobile", "мобільн", "послуг"]],
        [BankCategoryConcept.Housing] = [["housing", "home", "house", "rent", "житл", "дім", "будинок", "оренд", "квартир"]],
        [BankCategoryConcept.Healthcare] = [["health", "medical", "medicine", "pharmacy", "здоров", "медицин", "аптек", "лікув"]],
        [BankCategoryConcept.Beauty] = [["beauty", "cosmetic", "краса", "косметик", "салон"]],
        [BankCategoryConcept.Entertainment] = [["entertain", "розваг", "leisure", "fun", "hobby", "дозвілля"]],
        [BankCategoryConcept.Education] = [["educat", "освіт", "school", "study", "навчан", "курс"]],
        [BankCategoryConcept.Clothing] = [["cloth", "apparel", "fashion", "одяг", "взутт", "wear"]],
        [BankCategoryConcept.Travel] = [["travel", "trip", "vacation", "holiday", "tour", "подорож", "відпустк", "мандр", "туризм"]],
        [BankCategoryConcept.Gifts] = [["gift", "подарун", "дарунк", "present"]],
        [BankCategoryConcept.Donate] = [["donat", "charit", "благодійн", "пожертв", "волонтер"]],
        [BankCategoryConcept.Salary] = [["salary", "зарплат", "заробітн", "payroll", "wage"]],
        [BankCategoryConcept.Cashback] = [["cashback", "кешбек", "cash back"]],
        [BankCategoryConcept.Sales] = [["sale", "sales", "продаж"]],
        [BankCategoryConcept.Other] = [["other", "others", "misc", "miscellaneous", "інше", "інші", "різне", "прочее", "другое"]]
    };
}

internal readonly record struct MccRange(int From, int To, BankCategoryConcept Concept);

internal sealed record KeywordRule(BankCategoryConcept Concept, IReadOnlyList<KeywordNeedle> Needles)
{
    internal static KeywordRule Create(BankCategoryConcept concept, params string[] keywords)
        => new(concept, [.. keywords.Select(KeywordNeedle.Create)]);

    internal bool Matches(string normalizedText)
        => Needles.Any(n => n.Matches(normalizedText));
}

internal readonly record struct KeywordNeedle(string Value, bool Prefix)
{
    internal static KeywordNeedle Create(string keyword)
    {
        var prefix = keyword.EndsWith('*');
        var normalized = BankCategoryResolver.Normalize(prefix ? keyword[..^1] : keyword);

        return new KeywordNeedle(prefix ? normalized.TrimEnd() : normalized, prefix);
    }

    internal bool Matches(string normalizedText)
        => normalizedText.Contains(Value, StringComparison.Ordinal);
}
