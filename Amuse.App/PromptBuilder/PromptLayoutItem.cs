using Amuse.App.Resources;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using TensorStack.WPF.Controls;

namespace Amuse.App.PromptBuilder
{
    /// <summary>
    /// An element of a structured prompt: what it is, what it looks like, the words it shows and the box of the image it is placed in.
    /// </summary>
    public sealed class PromptLayoutItem : BoundingBox
    {
        private static readonly Brush ObjectBrush = CreateBrush(0x32, 0x96, 0xFA);
        private static readonly Brush CharacterBrush = CreateBrush(0x2E, 0xB8, 0x8A);
        private static readonly Brush TextBrush = CreateBrush(0xF0, 0x93, 0x1E);
        private PromptLayoutItemType _type;
        private string _caption;
        private string _text;
        private int _index;

        /// <summary>
        /// Initializes a new instance of the <see cref="PromptLayoutItem"/> class.
        /// </summary>
        public PromptLayoutItem()
        {
            Brush = ObjectBrush;
        }

        public PromptLayoutItemType Type
        {
            get { return _type; }
            set
            {
                if (!SetProperty(ref _type, value))
                    return;

                Brush = GetBrush(value);
                NotifyPropertyChanged(nameof(IsText));
                UpdateLabel();
            }
        }

        /// <summary>
        /// Gets or sets the id a structured prompt that names its elements gave the element, null for an element that was added here.
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// Gets or sets how the element relates to the other elements, a structured prompt that says so is written with it again.
        /// </summary>
        public string Relation { get; set; }

        /// <summary>
        /// Gets or sets the colors of the element as hexadecimal codes, a structured prompt that has them is written with them again. Null for none.
        /// </summary>
        public string[] Colors { get; set; }

        /// <summary>
        /// Gets or sets the description of the element, for words it is the look of the lettering.
        /// </summary>
        public string Caption
        {
            get { return _caption; }
            set
            {
                if (SetProperty(ref _caption, value))
                    UpdateLabel();
            }
        }

        /// <summary>
        /// Gets or sets the exact words the element shows, only used by an element of words.
        /// </summary>
        public string Text
        {
            get { return _text; }
            set
            {
                if (SetProperty(ref _text, value))
                    UpdateLabel();
            }
        }

        /// <summary>
        /// Gets or sets the number of the element, shown on its box.
        /// </summary>
        public int Index
        {
            get { return _index; }
            set
            {
                if (SetProperty(ref _index, value))
                    UpdateLabel();
            }
        }

        public bool IsText => _type == PromptLayoutItemType.Text;

        /// <summary>
        /// Gets a value indicating whether the element describes nothing, an element like that is not written to a prompt.
        /// </summary>
        public bool IsEmpty => string.IsNullOrWhiteSpace(_caption) && (!IsText || string.IsNullOrWhiteSpace(_text));


        /// <summary>
        /// Gets the label of the element, it is what a screen reader reads for the element in a list.
        /// </summary>
        public override string ToString()
        {
            return Label ?? string.Empty;
        }


        /// <summary>
        /// Updates the label on the box: the number of the element and its words or its description.
        /// </summary>
        private void UpdateLabel()
        {
            var name = IsText && !string.IsNullOrWhiteSpace(_text) ? $"“{_text.Trim()}”" : _caption?.Trim();
            Label = string.IsNullOrEmpty(name) ? $"{_index}" : $"{_index}  {name}";
        }


        /// <summary>
        /// Gets the brush the box of a type of element is drawn with.
        /// </summary>
        /// <param name="type">The type of element.</param>
        private static Brush GetBrush(PromptLayoutItemType type)
        {
            return type switch
            {
                PromptLayoutItemType.Character => CharacterBrush,
                PromptLayoutItemType.Text => TextBrush,
                _ => ObjectBrush
            };
        }


        /// <summary>
        /// Creates a brush that can be used from any thread.
        /// </summary>
        /// <param name="r">The red.</param>
        /// <param name="g">The green.</param>
        /// <param name="b">The blue.</param>
        private static Brush CreateBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }


    /// <summary>
    /// The type of an element of a structured prompt.
    /// </summary>
    public enum PromptLayoutItemType
    {
        [Display(Name = "PromptLayoutItemType0", ResourceType = typeof(AppEnums))]
        Object = 0,

        [Display(Name = "PromptLayoutItemType1", ResourceType = typeof(AppEnums))]
        Character = 1,

        [Display(Name = "PromptLayoutItemType2", ResourceType = typeof(AppEnums))]
        Text = 2
    }
}
