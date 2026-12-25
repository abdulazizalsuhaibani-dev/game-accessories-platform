namespace src.Database
{
    public record SeedReview(int Rating, string Comment);

    // Name and NameAr leave the brand out; the seeder puts it in front of both.
    public record SeedProduct(
        string Brand,
        string Name,
        string NameAr,
        string Color,
        decimal Price,
        int Stock,
        decimal Discount,
        string Description,
        string DescriptionAr,
        params SeedReview[] Reviews
    );

    public record SeedCategory(string Name, string Image, SeedProduct[] Products);

    /// <summary>
    /// The demo catalogue. Every brand, product and reviewer here is made up.
    ///
    /// - Category names have to match the keys in frontend/src/utils/categoryLabel.js,
    ///   which is where their Arabic labels and icons come from.
    /// - Colours are the three the storefront's colour filter offers.
    /// - Images are paths on the storefront itself (frontend/public/demo-products), so
    ///   the demo depends on no third-party host. The seeder puts Storefront:BaseUrl in
    ///   front, because the API only accepts a product back with an absolute https
    ///   image; if one is missing, ImageWell draws its built-in sketch instead.
    /// - NameAr follows the house style: Latin brand and model, then a short Arabic
    ///   descriptor, with the colour last.
    /// </summary>
    public static class SeedCatalogue
    {
        public static readonly (string FirstName, string LastName)[] Reviewers =
        {
            ("Lina", "Demo"),
            ("Sami", "Demo"),
            ("Maya", "Demo")
        };

        public static readonly SeedCategory[] Categories =
        {
            new("Mice", "/demo-products/mouse.svg", new SeedProduct[]
            {
                new("Nebrix", "Glide 60 Wireless Gaming Mouse", "Glide 60 — فأرة ألعاب لاسلكية، أسود",
                    "Black", 59.99m, 42, 0,
                    "A 60 g wireless mouse with a 26,000 DPI optical sensor and up to 80 hours on a charge.",
                    "فأرة لاسلكية بوزن 60 غرامًا ومستشعر بصري بدقة 26000 DPI وبطارية تدوم حتى 80 ساعة.",
                    new SeedReview(5, "Very light, and the battery easily lasts my whole week."),
                    new SeedReview(5, "Tracks perfectly on a cloth pad.")),
                new("Nebrix", "Glide Mini Gaming Mouse", "Glide Mini — فأرة ألعاب صغيرة، أبيض",
                    "White", 39.99m, 18, 15,
                    "A compact wired mouse for smaller hands, with six programmable buttons and a flexible cable.",
                    "فأرة سلكية صغيرة الحجم لليد الصغيرة، بستة أزرار قابلة للبرمجة وسلك مرن.",
                    new SeedReview(4, "Great size for me. I would have liked a longer cable.")),
                new("Kestrivo", "Talon MMO Gaming Mouse", "Talon — فأرة ألعاب بـ 12 زرًا جانبيًا",
                    "Black", 74.99m, 7, 0,
                    "Twelve side buttons under the thumb, a contoured palm rest and on-board profile memory.",
                    "اثنا عشر زرًا جانبيًا تحت الإبهام، ومسند مريح لراحة اليد، وذاكرة داخلية لحفظ الإعدادات.",
                    new SeedReview(4, "Takes a few days to learn the buttons, then you can't go back."))
            }),
            new("Keyboards", "/demo-products/keyboard.svg", new SeedProduct[]
            {
                new("Halcyra", "Strata 75 Mechanical Keyboard", "Strata 75 — لوحة مفاتيح ميكانيكية، أسود",
                    "Black", 119.00m, 25, 0,
                    "A 75% board with hot-swappable linear switches, sound-dampening foam and per-key lighting.",
                    "لوحة مفاتيح بحجم 75% بمفاتيح خطية قابلة للتبديل وطبقة عازلة للصوت وإضاءة لكل مفتاح.",
                    new SeedReview(5, "The quietest mechanical keyboard I have used."),
                    new SeedReview(4, "Solid build. The software could be simpler.")),
                new("Halcyra", "Strata TKL Wireless Keyboard", "Strata TKL — لوحة مفاتيح لاسلكية، أبيض",
                    "White", 149.00m, 12, 20,
                    "Tenkeyless and wireless over 2.4 GHz or Bluetooth, with a machined volume dial.",
                    "لوحة مفاتيح لاسلكية من دون لوحة أرقام، تعمل عبر 2.4GHz أو Bluetooth، مع قرص للتحكم بالصوت.",
                    new SeedReview(5, "Switching between my PC and tablet is instant.")),
                new("Drovanta", "Pulse 60 Compact Keyboard", "Pulse 60 — لوحة مفاتيح مدمجة 60%، فضي",
                    "Silver", 69.50m, 0, 0,
                    "A 60% wired keyboard with tactile switches and double-shot keycaps that won't fade.",
                    "لوحة مفاتيح سلكية بحجم 60% بمفاتيح لمسية وأغطية مزدوجة الطبقة لا يبهت لونها.",
                    new SeedReview(3, "Nice to type on, but I miss the arrow keys."))
            }),
            new("Headsets", "/demo-products/headset.svg", new SeedProduct[]
            {
                new("Drovanta", "Echo 7 Wireless Headset", "Echo 7 — سماعة ألعاب لاسلكية، أسود",
                    "Black", 129.99m, 31, 0,
                    "Low-latency wireless audio, 50 mm drivers, a detachable microphone and 45 hours of battery.",
                    "صوت لاسلكي منخفض التأخير، ومحركات صوت 50 مم، وميكروفون قابل للفصل، وبطارية تدوم 45 ساعة.",
                    new SeedReview(5, "Footsteps are really clear and it stays comfortable for hours."),
                    new SeedReview(4, "My team says the microphone sounds great.")),
                new("Drovanta", "Echo 3 Stereo Headset", "Echo 3 — سماعة ألعاب سلكية، أبيض",
                    "White", 44.99m, 54, 10,
                    "A lightweight wired headset with a 3.5 mm plug, so it works with a PC, console or phone.",
                    "سماعة سلكية خفيفة بمقبس 3.5 مم تعمل مع الحاسوب وأجهزة الألعاب والهاتف.",
                    new SeedReview(4, "Hard to beat for the price.")),
                new("Kestrivo", "Aerie Surround Headset", "Aerie — سماعة ألعاب بصوت محيطي، فضي",
                    "Silver", 99.00m, 9, 0,
                    "Virtual 7.1 surround sound, breathable fabric cushions and a flip-to-mute microphone.",
                    "صوت محيطي افتراضي 7.1، ووسائد قماشية تسمح بمرور الهواء، وميكروفون يُكتم برفعه.",
                    new SeedReview(4, "The fabric cushions are much cooler in summer."))
            }),
            new("Controllers", "/demo-products/controller.svg", new SeedProduct[]
            {
                new("Kestrivo", "Rift Pro Wireless Controller", "Rift Pro — وحدة تحكم لاسلكية، أسود",
                    "Black", 89.99m, 22, 0,
                    "Drift-resistant magnetic sticks, adjustable triggers and two remappable rear paddles.",
                    "عصي تحكم مغناطيسية مقاومة للانحراف، وأزرار خلفية قابلة للتخصيص، ومقابض ضغط قابلة للضبط.",
                    new SeedReview(5, "The rear paddles changed how I play."),
                    new SeedReview(5, "Sticks feel precise and the grip is excellent.")),
                new("Kestrivo", "Rift Wired Controller", "Rift — وحدة تحكم سلكية، أبيض",
                    "White", 34.99m, 60, 0,
                    "A plug-and-play USB-C controller with textured grips and a three-metre braided cable.",
                    "وحدة تحكم USB-C جاهزة للاستخدام فورًا، بمقابض محببة وسلك مجدول بطول 3 أمتار.",
                    new SeedReview(4, "A good spare for when friends come over.")),
                new("Nebrix", "Arcade One Fight Stick", "Arcade One — عصا ألعاب قتالية، أسود",
                    "Black", 159.00m, 5, 0,
                    "A full-size lever and eight low-profile buttons in a weighted case that stays put.",
                    "عصا تحكم بالحجم الكامل وثمانية أزرار منخفضة في هيكل ثقيل ثابت على الطاولة.")
            }),
            new("Monitors", "/demo-products/monitor.svg", new SeedProduct[]
            {
                new("Halcyra", "Vista 27 QHD Gaming Monitor", "Vista 27 — شاشة ألعاب QHD بتردد 180Hz",
                    "Black", 279.00m, 14, 0,
                    "A 27-inch QHD IPS panel at 180 Hz with a 1 ms response time and a height-adjustable stand.",
                    "شاشة IPS مقاس 27 بوصة بدقة QHD وتردد 180Hz واستجابة 1ms وحامل قابل لضبط الارتفاع.",
                    new SeedReview(5, "Colours look right straight out of the box."),
                    new SeedReview(4, "Smooth and sharp. The built-in speakers are only okay.")),
                new("Halcyra", "Vista 34 Ultrawide Monitor", "Vista 34 — شاشة ألعاب منحنية 34 بوصة",
                    "Black", 449.00m, 6, 12,
                    "A curved 34-inch ultrawide at 144 Hz, with picture-by-picture for two inputs at once.",
                    "شاشة منحنية فائقة العرض مقاس 34 بوصة بتردد 144Hz، تعرض مصدرين جنبًا إلى جنب.",
                    new SeedReview(5, "Racing games on this are something else."))
            }),
            new("Chairs", "/demo-products/chair.svg", new SeedProduct[]
            {
                new("Drovanta", "Haven Ergonomic Gaming Chair", "Haven — كرسي ألعاب مريح، أسود",
                    "Black", 249.00m, 11, 0,
                    "Adjustable lumbar support, 4D armrests and a mesh back rated for loads up to 130 kg.",
                    "دعم قابل للضبط لأسفل الظهر، ومساند ذراع 4D، وظهر شبكي يتحمل وزنًا حتى 130 كغ.",
                    new SeedReview(5, "My back has stopped complaining after long sessions.")),
                new("Drovanta", "Haven Lite Gaming Chair", "Haven Lite — كرسي ألعاب، أبيض",
                    "White", 169.00m, 16, 0,
                    "A simpler Haven with a reclining back, a padded seat and quiet castors for hard floors.",
                    "نسخة أبسط من Haven بظهر قابل للإمالة ومقعد مبطن وعجلات هادئة للأرضيات الصلبة.",
                    new SeedReview(4, "Assembled in twenty minutes, and very comfortable."))
            })
        };
    }
}
