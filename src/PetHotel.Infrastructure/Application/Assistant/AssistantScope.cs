using System.Globalization;
using System.Text;

namespace PetHotel.Infrastructure.Application.Assistant;

public enum AssistantTopic
{
    OutsideScope, Spa, SpaPrice, Hotel, HotelPrice, Policy, Contact, NextStep, Payment, GoogleSignIn,
    Password, Greeting, Thanks, HotelHours, Register, PetProfile, Introduction, ServiceAdvice, Preparation, ManageBooking, StayWithSpa, HumanSupport
}
public enum AssistantPage
{
    General, StaySearch, StayPets, StayQuote, StayPending, StayDetails, Spa, SpaBooking, SpaQuote, SpaDetails,
    Payment, PaymentPending, PaymentConfirmed, PaymentRetry, Account, PetProfile
}

public static class AssistantScope
{
    public static AssistantPage Page(string? context) => context switch
    {
        "stay-search" => AssistantPage.StaySearch,
        "stay-pets" => AssistantPage.StayPets,
        "stay-quote" => AssistantPage.StayQuote,
        "stay-pending" => AssistantPage.StayPending,
        "stay-details" => AssistantPage.StayDetails,
        "spa" => AssistantPage.Spa,
        "spa-booking" => AssistantPage.SpaBooking,
        "spa-quote" => AssistantPage.SpaQuote,
        "spa-details" => AssistantPage.SpaDetails,
        "payment" => AssistantPage.Payment,
        "payment-pending" => AssistantPage.PaymentPending,
        "payment-confirmed" => AssistantPage.PaymentConfirmed,
        "payment-retry" => AssistantPage.PaymentRetry,
        "account" => AssistantPage.Account,
        "pet-profile" => AssistantPage.PetProfile,
        _ => AssistantPage.General
    };

    public static AssistantTopic ConversationTopic(string? service) => service switch
    {
        "stay" => AssistantTopic.Hotel,
        "spa" => AssistantTopic.Spa,
        "account" => AssistantTopic.Register,
        "pet" => AssistantTopic.PetProfile,
        _ => AssistantTopic.OutsideScope
    };

    public static string? ServiceFor(AssistantTopic topic) => topic switch
    {
        AssistantTopic.Hotel or AssistantTopic.HotelPrice or AssistantTopic.HotelHours or AssistantTopic.StayWithSpa => "stay",
        AssistantTopic.Spa or AssistantTopic.SpaPrice => "spa",
        AssistantTopic.Register or AssistantTopic.GoogleSignIn or AssistantTopic.Password => "account",
        AssistantTopic.PetProfile => "pet",
        _ => null
    };

    public static AssistantTopic Classify(string text, AssistantPage page = AssistantPage.General,
        AssistantTopic previous = AssistantTopic.OutsideScope)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 500) return AssistantTopic.OutsideScope;
        var normalized = string.Concat(text.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))
            .Select(c => char.IsLetterOrDigit(c) ? c : ' '));
        var tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var utterance = string.Join(' ', tokens);
        if (TrySmallTalk(tokens) is { } social) return social;
        var question = " " + utterance + " ";
        bool Has(params string[] terms) => terms.Any(term => question.Contains($" {term} ", StringComparison.Ordinal));
        if (Has("viet code", "du doan chung khoan", "nha khoa", "iphone", "dat phong khach san o da lat"))
            return AssistantTopic.OutsideScope;

        // Explicit requests for a person outrank page context and generative answers.
        if (!Has("khong muon noi chuyen voi nhan vien", "khong can gap nhan vien", "khong muon gap nhan vien") && Has("noi chuyen voi nhan vien", "gap nhan vien", "chat voi nhan vien", "ket noi nhan vien",
            "chuyen sang nhan vien", "chuyen tiep nhan vien", "chuyen cho nhan vien", "noi chuyen voi nguoi that",
            "gap nguoi that", "chat voi nguoi that", "ho tro truc tiep", "tu van vien", "human agent", "talk to a human",
            "talk to staff", "live agent", "lien he nhan vien", "can nhan vien ho tro", "chuyen nhan vien"))
            return AssistantTopic.HumanSupport;

        var myPet = Has("mypet", "my pet");
        var spa = Has("spa", "grooming", "tia long", "cat long", "cham soc long", "tam cho", "tam meo", "tam cho be",
            "tam say", "tam thu cung", "tam luon", "cat mong");
        var hotel = Has("luu tru", "khach san thu cung", "pet hotel", "gui be", "gui thu cung", "gui cho", "gui meo",
            "trong giu", "giu cho", "giu meo", "qua dem", "dat phong", "gia phong", "cho trong", "con phong", "phong nao");
        var price = Has("gia", "phi", "bao nhieu", "price", "how much");
        var policy = Has("chinh sach", "faq", "quy dinh", "dieu kien", "tiem phong", "vaccine", "vac xin", "huy", "doi lich", "hoan coc", "hoan tien", "giay to");
        var inBooking = page is AssistantPage.StaySearch or AssistantPage.StayPets or AssistantPage.StayQuote or AssistantPage.StayPending or AssistantPage.StayDetails
            or AssistantPage.Spa or AssistantPage.SpaBooking or AssistantPage.SpaQuote or AssistantPage.SpaDetails;
        var inPayment = page is AssistantPage.Payment or AssistantPage.PaymentPending or AssistantPage.PaymentConfirmed or AssistantPage.PaymentRetry;
        var inStay = page is AssistantPage.StaySearch or AssistantPage.StayPets or AssistantPage.StayQuote or AssistantPage.StayPending or AssistantPage.StayDetails;

        if (Has("dia chi", "gio mo cua", "may gio mo cua", "may gio dong cua", "hotline", "so dien thoai", "lien he", "contact") ||
            myPet && Has("o dau")) return AssistantTopic.Contact;
        if (Has("ban la ai", "may la ai", "may lam gi", "may giup duoc gi", "ban giup duoc gi", "may tu van gi"))
            return AssistantTopic.Introduction;
        if (Has("chuan bi", "mang theo", "dem theo", "tiem phong", "vaccine", "vac xin", "so tiem", "giay to") &&
            (hotel || spa || myPet || inBooking || Has("be", "cho", "meo", "thu cung")))
            return AssistantTopic.Preparation;
        if (Has("huy don", "huy lich", "huy dat phong", "huy dat cho", "doi lich", "doi ngay", "doi gio", "xem don",
            "don cua toi", "kiem tra don", "xem lai lich")) return AssistantTopic.ManageBooking;
        if (policy && (myPet || hotel || spa || inBooking)) return AssistantTopic.Policy;
        if (Has("vnpay", "dat coc", "thanh toan", "chuyen khoan", "giao dich") && (myPet || hotel || spa || inBooking || inPayment))
            return AssistantTopic.Payment;
        if (Has("quen mat khau", "dat lai mat khau", "doi mat khau")) return AssistantTopic.Password;
        if (Has("dang nhap google", "dang nhap voi google", "dang nhap bang google") ||
            Has("google") && (myPet || page == AssistantPage.Account)) return AssistantTopic.GoogleSignIn;
        if (Has("tao tai khoan", "mo tai khoan", "lap tai khoan", "dang ky tai khoan", "dang ky mypet") ||
            page == AssistantPage.Account && Has("dang ky")) return AssistantTopic.Register;
        if (Has("them thu cung", "them be", "them ho so", "tao ho so", "dang ky thu cung", "tao profile be"))
            return AssistantTopic.PetProfile;
        if (page != AssistantPage.General && Has("tiep theo", "bam nut nao") ||
            page == AssistantPage.StayPets && Has("khong chon duoc be", "khong the chon be", "trung lich"))
            return AssistantTopic.NextStep;
        if (hotel && spa && !Has("khac gi", "khac nhau", "phan biet", "so sanh", "dich vu nao", "nen chon", "nen dat"))
            return AssistantTopic.StayWithSpa;
        if (hotel && spa || Has("tu van", "goi y", "nen chon", "nen dat", "lan dau", "dich vu gi", "co nhung dich vu nao",
            "ban tu sang toi chieu", "ban tu sang den chieu", "di cong tac", "di du lich"))
            return AssistantTopic.ServiceAdvice;
        if (spa) return price ? AssistantTopic.SpaPrice : AssistantTopic.Spa;
        if (Has("theo gio", "24 gio", "24 tieng", "theo ngay") && (hotel || inStay || previous == AssistantTopic.Hotel))
            return AssistantTopic.HotelHours;
        if (hotel || myPet && Has("phong", "dat cho", "dat lich", "dich vu", "stay", "booking"))
            return price ? AssistantTopic.HotelPrice : AssistantTopic.Hotel;
        if (price && previous is AssistantTopic.Spa or AssistantTopic.Hotel)
            return previous == AssistantTopic.Spa ? AssistantTopic.SpaPrice : AssistantTopic.HotelPrice;
        if (price && page is AssistantPage.Spa or AssistantPage.SpaBooking or AssistantPage.SpaQuote or AssistantPage.SpaDetails)
            return AssistantTopic.SpaPrice;
        if (price && page is AssistantPage.StaySearch or AssistantPage.StayPets or AssistantPage.StayQuote or AssistantPage.StayDetails)
            return AssistantTopic.HotelPrice;
        if (previous is AssistantTopic.Register or AssistantTopic.PetProfile && Has("o dau", "bam o dau", "can gi", "lam sao", "nhu the nao"))
            return previous;
        return AssistantTopic.OutsideScope;
    }

    private static AssistantTopic? TrySmallTalk(string[] tokens)
    {
        var end = tokens.Length;
        while (end > 0 && tokens[end - 1] is "oi" or "nha" or "nhe" or "a" or "ah" or "ne" or "do") end--;
        var words = string.Join(' ', tokens[..end]);
        return words switch
        {
            "hi" or "hi may" or "hello" or "hello may" or "hey" or "hey may" or "alo" or "alo may" or
            "chao" or "chao may" or "chao ban" or "xin chao" or "xin chao may" or "chao tro ly" or "may" or
            "may co do khong" or "co ai khong" or "may oi hello" or "may oi chao" => AssistantTopic.Greeting,
            "cam on" or "cam on may" or "cam on ban" or "thanks" or "thanks may" or "thank you" or "ok cam on" => AssistantTopic.Thanks,
            _ => null
        };
    }
}
