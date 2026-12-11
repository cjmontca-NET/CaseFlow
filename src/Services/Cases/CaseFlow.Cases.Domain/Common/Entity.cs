namespace CaseFlow.Cases.Domain.Common;

public interface IDomainEvent;

/// <summary>Aggregate root base: identity plus a buffer of domain events raised by behaviour.</summary>
public abstract class AggregateRoot
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public Guid Id { get; protected init; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}

public sealed class DomainException(string message) : Exception(message);
