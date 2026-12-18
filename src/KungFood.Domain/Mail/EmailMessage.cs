namespace KungFood.Domain.Mail;

/// <summary>A plain-text email to one address. The sender's address is the server's setting, not the message's.</summary>
public sealed record EmailMessage(string To, string Subject, string Text);
