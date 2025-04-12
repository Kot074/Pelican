namespace Pelican.Storage.Models
{
    /// <summary>
    /// Модель пользователя системы.
    /// </summary>
    public class User
    {
        /// <summary>
        /// Идентификатор.
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Имя.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Фамилия.
        /// </summary>
        public string Lastname { get; set; }

        /// <summary>
        /// Отчество.
        /// </summary>
        public string Patronymic { get; set; }

        /// <summary>
        /// Адрес электронной почты.
        /// </summary>
        public string Email { get; set; }

        /// <summary>
        /// Номер телефона.
        /// </summary>
        public string Phone { get; set; }

        /// <summary>
        /// Дата рождения.
        /// </summary>
        public DateOnly Birthday { get; set; }

        /// <summary>
        /// Зашифрованный пароль.
        /// </summary>
        public string Key { get; set; }
    }
}
