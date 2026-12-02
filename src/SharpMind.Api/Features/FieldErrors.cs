namespace SharpMind.Api.Features;

// Validation messages reach people as they are; {0} is the Ukrainian name of the field.
public static class FieldErrors
{
    public const string Empty = "Заповніть поле «{0}».";
    public const string TooLong = "Поле «{0}» може містити до {1} символів.";
    public const string WrongLength = "Поле «{0}» має містити від {2} до {1} символів.";
    public const string OutOfRange = "Поле «{0}» має бути від {1} до {2}.";
    public const string NotAllowed = "Поле «{0}» має неприпустиме значення.";
    public const string NotAnEmail = "Укажіть правильну адресу пошти.";
}
