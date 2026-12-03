namespace ModularSyncedList
{
    // Turns one custom value type into bytes and back (concept.md section 4, "Field values as bytes").
    // Read must read exactly what Write wrote. Register it once at startup with ValueSerializers.Register.
    public interface IValueSerializer<T>
    {
        void Write(PayloadWriter writer, T value);
        T Read(PayloadReader reader);
    }
}
