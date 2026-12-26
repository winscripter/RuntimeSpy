// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy.
//
//  RuntimeSpy is free software: you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation, either version 3 of the License, or
//  (at your option) any later version.
//
//  RuntimeSpy is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY, without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with RuntimeSpy. If not, see <https://www.gnu.org/licenses/>.
//

using Microsoft;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Tagging;
using System;
using System.ComponentModel.Composition;

namespace RuntimeSpy.Text.Classification {
    /// <summary>
    /// Gives each text view the classifier of everything shown in it: the classification tags of its view tag aggregator.
    /// </summary>
    /// <remarks>
    /// The classifier is made once, kept in the view's properties, and classifies spans of the view's edit buffer.
    /// </remarks>
    [Export(typeof(IViewClassifierAggregatorService))]
    public sealed class ViewClassifierAggregatorService : IViewClassifierAggregatorService {
        readonly IViewTagAggregatorFactoryService tagAggregatorFactory;
        readonly IClassificationTypeRegistryService registry;

        /// <summary>
        /// Creates the service.
        /// </summary>
        /// <param name="tagAggregatorFactory">Creates the view tag aggregators of classification tags.</param>
        /// <param name="registry">Creates the transient types of overlapping classifications.</param>
        [ImportingConstructor]
        public ViewClassifierAggregatorService(IViewTagAggregatorFactoryService tagAggregatorFactory, IClassificationTypeRegistryService registry) {
            this.tagAggregatorFactory = tagAggregatorFactory ?? throw new ArgumentNullException(nameof(tagAggregatorFactory));
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        /// <summary>
        /// Gets the classifier of a view.
        /// </summary>
        /// <param name="textView">The view.</param>
        /// <returns>The classifier, disposed when the view closes.</returns>
        public IClassifier GetClassifier(ITextView textView) {
            Requires.NotNull(textView, nameof(textView));
            return textView.Properties.GetOrCreateSingletonProperty(typeof(ViewClassifierAggregatorService), () => {
                ClassifierAggregator classifier = new(textView.TextBuffer, tagAggregatorFactory.CreateTagAggregator<IClassificationTag>(textView, TagAggregatorOptions.MapByContentType), registry);
                textView.Closed += (sender, e) => classifier.Dispose();
                return classifier;
            });
        }
    }
}
