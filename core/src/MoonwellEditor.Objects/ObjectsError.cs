namespace MoonwellEditor.Objects;

/// <summary>Why a message about the map's objects is refused.</summary>
public enum ObjectsError
{
    /// <summary>The kind has no such object.</summary>
    NoObject,

    /// <summary>The object has no such field, or not at that level.</summary>
    NoField,

    /// <summary>Text in a number field.</summary>
    NotNumber,

    /// <summary>
    /// A value the field does not take: a yes/no field's other than 1 and 0, a choice's not on its list, more levels than an
    /// object can have.
    /// </summary>
    BadValue,

    /// <summary>Text a map file cannot hold.</summary>
    BadText,

    /// <summary>The kind or the object cannot be edited; the message says why.</summary>
    ReadOnly,

    /// <summary>A new object's id is not four characters from <c>!</c> to <c>~</c>, or has a comma.</summary>
    IdInvalid,

    /// <summary>Another object of the kind has the id.</summary>
    IdTaken,

    /// <summary>The object is one of the campaign that the map is in, where it can be deleted.</summary>
    OfCampaign,
}
